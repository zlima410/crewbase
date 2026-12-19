using FlooringManager.Application.Auth;
using FlooringManager.Application.Companies;
using FlooringManager.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FlooringManager.Infrastructure.Companies;

public sealed class CompanyTimeZoneProvider(ApplicationDbContext db, ICurrentUserService currentUserService) : ICompanyTimeZoneProvider
{
    private CompanyTimeZone? _cached;

    public async Task<CompanyTimeZone> GetAsync(CancellationToken cancellationToken = default)
    {
        if (_cached is not null) return _cached;

        var user = await currentUserService.RequireAsync(cancellationToken);

        var timeZoneId = await db.Companies
            .AsNoTracking()
            .Where(c => c.Id == user.CompanyId)
            .Select(c => c.TimeZoneId)
            .FirstOrDefaultAsync(cancellationToken);

        return _cached = CompanyTimeZone.From(timeZoneId);
    }
}