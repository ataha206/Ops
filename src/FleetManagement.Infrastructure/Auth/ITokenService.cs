using FleetManagement.Infrastructure.Identity;

namespace FleetManagement.Infrastructure.Auth;

public interface ITokenService
{
    Task<AuthTokenResult> CreateTokenAsync(ApplicationUser user, CancellationToken cancellationToken = default);
}

public sealed record AuthTokenResult(string AccessToken, DateTime ExpiresAtUtc);
