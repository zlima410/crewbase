using FlooringManager.Application.Auth;
using FlooringManager.Application.Companies;

namespace FlooringManager.Infrastructure.Companies;

/// <summary>
/// Resolves the caller company's zone from the already-loaded current user, so a
/// schedule request costs no extra round trip for it.
/// </summary>
public sealed class CompanyTimeZoneProvider(ICurrentUserService currentUserService) : ICompanyTimeZoneProvider
{
    private CompanyTimeZone? _cached;

    public async Task<CompanyTimeZone> GetAsync(CancellationToken cancellationToken = default)
    {
        if (_cached is not null) return _cached;

        var user = await currentUserService.RequireAsync(cancellationToken);

        return _cached = CompanyTimeZone.From(user.CompanyTimeZoneId);
    }
}
