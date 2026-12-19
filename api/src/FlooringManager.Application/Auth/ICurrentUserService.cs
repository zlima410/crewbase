using FlooringManager.Domain.Shared;

namespace FlooringManager.Application.Auth;

public sealed record CurrentUser(Guid UserId, Guid CompanyId, Guid AuthProviderUserId, string FirstName, string LastName, string Email, UserRole Role, bool IsActive, string CompanyTimeZoneId);

public interface ICurrentUserService
{
    Task<CurrentUser?> GetAsync(CancellationToken cancellationToken = default);
}