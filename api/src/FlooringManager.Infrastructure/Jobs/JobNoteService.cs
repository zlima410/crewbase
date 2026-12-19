using FlooringManager.Application.Auth;
using FlooringManager.Application.Jobs;
using FlooringManager.Domain.Jobs;
using FlooringManager.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FlooringManager.Infrastructure.Jobs;

public sealed class JobNoteService(
    ApplicationDbContext db,
    ICurrentUserService currentUserService,
    TimeProvider timeProvider) : IJobNoteService
{
    public async Task<IReadOnlyList<JobNoteResponse>?> ListAsync(Guid jobId, CancellationToken ct)
    {
        var user = await currentUserService.RequireAsync(ct);

        if (!await JobExistsAsync(user.CompanyId, jobId, ct)) return null;

        return await db.JobNotes
            .AsNoTracking()
            .ForCompany(user.CompanyId)
            .Where(n => n.JobId == jobId)
            .Join(db.Users, n => n.AuthorUserId, u => u.Id, (n, u) => new { n, u.FirstName, u.LastName })
            .OrderBy(x => x.n.CreatedAt)
            .ThenBy(x => x.n.Id)
            .Select(x => new JobNoteResponse(
                x.n.Id,
                x.n.JobId,
                x.n.Text,
                x.n.AuthorUserId,
                x.FirstName + " " + x.LastName,
                x.n.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<JobNoteResponse?> CreateAsync(Guid jobId, CreateJobNoteRequest request, CancellationToken ct)
    {
        var user = await currentUserService.RequireAsync(ct);

        if (!await JobExistsAsync(user.CompanyId, jobId, ct)) return null;

        var note = new JobNote
        {
            Id = Guid.NewGuid(),
            CompanyId = user.CompanyId,
            JobId = jobId,
            AuthorUserId = user.UserId,
            Text = request.Text.Trim(),
            CreatedAt = timeProvider.GetUtcNow()
        };

        db.JobNotes.Add(note);
        await db.SaveChangesAsync(ct);

        return new JobNoteResponse(
            note.Id, note.JobId, note.Text, note.AuthorUserId,
            $"{user.FirstName} {user.LastName}", note.CreatedAt);
    }

    private Task<bool> JobExistsAsync(Guid companyId, Guid jobId, CancellationToken ct) =>
        db.Jobs.AsNoTracking().ForCompany(companyId).AnyAsync(j => j.Id == jobId, ct);
}
