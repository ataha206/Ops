using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FleetManagement.Application.Abstractions;
using FleetManagement.Application.Security;
using Microsoft.AspNetCore.Http;

namespace FleetManagement.Infrastructure.Tenancy;

public sealed class HttpTenantContext : ITenantContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpTenantContext(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? TenantId
    {
        get
        {
            var raw = _httpContextAccessor.HttpContext?.User.FindFirst("tenant_id")?.Value;
            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }

    public bool IsPlatformAdmin =>
        _httpContextAccessor.HttpContext?.User.IsInRole(AppRoles.PlatformAdmin) ?? false;

    public Guid? UserId
    {
        get
        {
            var ctx = _httpContextAccessor.HttpContext;
            if (ctx == null) return null;
            var sub = ctx.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                      ?? ctx.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(sub, out var id) ? id : null;
        }
    }

    public Guid? DriverId
    {
        get
        {
            var raw = _httpContextAccessor.HttpContext?.User.FindFirst("driver_id")?.Value;
            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }

    public Guid? PersonId
    {
        get
        {
            var raw = _httpContextAccessor.HttpContext?.User.FindFirst("person_id")?.Value;
            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }
}
