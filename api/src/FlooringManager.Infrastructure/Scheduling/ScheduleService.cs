using FlooringManager.Application.Auth;
using FlooringManager.Application.Companies;
using FlooringManager.Application.Scheduling;
using FlooringManager.Domain.Jobs;
using FlooringManager.Infrastructure.Common;
using FlooringManager.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FlooringManager.Infrastructure.Scheduling;

public sealed class ScheduleService(
    ApplicationDbContext db,
    ICurrentUserService currentUserService,
    ICompanyTimeZoneProvider timeZones) : IScheduleService
{
    public async Task<ScheduleResponse> GetAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        var user = await currentUserService.RequireAsync(ct);
        var zone = await timeZones.GetAsync(ct);
        var (startUtc, endUtc) = ScheduleWindow.ToUtcRange(from, to, zone.Zone);

        // A job overlaps [startUtc, endUtc) if it starts before the range ends and
        // either starts inside it or is still running when it begins. A job with no
        // end is a single point at its start. The end is exclusive, so a job that
        // ends at exactly local midnight does not spill onto the next day.
        var rows = await db.Jobs
            .AsNoTracking()
            .ForCompany(user.CompanyId)
            .Where(j => j.Status != JobStatus.Cancelled)
            .Where(j => j.ScheduledStart != null && j.ScheduledStart < endUtc)
            .Where(j => j.ScheduledStart >= startUtc || (j.ScheduledEnd != null && j.ScheduledEnd > startUtc))
            .Join(db.Customers, j => j.CustomerId, c => c.Id, (j, c) => new { j, c })
            .Join(db.Properties, x => x.j.PropertyId, p => p.Id, (x, p) => new { x.j, x.c, p })
            .OrderBy(x => x.j.ScheduledStart)
            .ThenBy(x => x.j.JobNumber)
            .Select(x => new
            {
                x.j.Id,
                x.j.JobNumber,
                x.j.Status,
                x.j.CustomerId,
                x.c.FirstName,
                x.c.LastName,
                x.p.StreetAddress,
                x.p.City,
                x.p.State,
                x.p.PostalCode,
                x.j.ScheduledStart,
                x.j.ScheduledEnd
            })
            .ToListAsync(ct);

        var jobIds = rows.Select(r => r.Id).ToList();

        var workTypes = (await db.JobRooms
                .AsNoTracking()
                .Where(r => jobIds.Contains(r.JobId))
                .Select(r => new { r.JobId, r.WorkType, r.Position })
                .ToListAsync(ct))
            .GroupBy(r => r.JobId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<Domain.Estimates.WorkType>)g
                    .OrderBy(r => r.Position)
                    .Select(r => r.WorkType)
                    .Distinct()
                    .ToList());

        var items = rows.Select(r => new ScheduleItem(
            r.Id,
            r.JobNumber,
            r.Status,
            r.CustomerId,
            $"{r.FirstName} {r.LastName}",
            AddressText.Format(r.StreetAddress, r.City, r.State, r.PostalCode),
            r.ScheduledStart!.Value,
            r.ScheduledEnd,
            workTypes.GetValueOrDefault(r.Id, []))).ToList();

        return new ScheduleResponse(from, to, zone.Id, items);
    }
}
