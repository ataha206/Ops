using FleetManagement.Application.Security;
using FleetManagement.Infrastructure.Auth;
using FleetManagement.Infrastructure.Identity;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly ITokenService _tokens;
    private readonly FleetDbContext _db;

    public AuthController(UserManager<ApplicationUser> users, ITokenService tokens, FleetDbContext db)
    {
        _users = users;
        _tokens = tokens;
        _db = db;
    }

    public sealed record LoginRequest(string Email, string Password);

    public sealed record LoginResponse(
        string AccessToken,
        DateTime ExpiresAtUtc,
        string[] Roles,
        Guid? TenantId,
        Guid? DriverId,
        Guid? PersonId,
        IReadOnlyList<Guid>? AssignedVehicleIds);

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await _users.FindByEmailAsync(request.Email);
        if (user == null)
            return Unauthorized();

        if (!await _users.CheckPasswordAsync(user, request.Password))
            return Unauthorized();

        if (user.TenantId.HasValue)
        {
            var tenant = await _db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == user.TenantId.Value, cancellationToken);
            if (tenant == null || !tenant.IsActive)
                return Unauthorized();
        }

        var isPlatformAdmin = await _users.IsInRoleAsync(user, AppRoles.PlatformAdmin);
        var isTenantAdmin = await _users.IsInRoleAsync(user, AppRoles.TenantAdmin);
        var isTenantMember = await _users.IsInRoleAsync(user, AppRoles.TenantMember);

        if (isPlatformAdmin)
        {
            if (user.TenantId.HasValue)
                return Unauthorized();
        }
        else if (user.TenantId.HasValue && (isTenantAdmin || isTenantMember)) { }
        else
            return Unauthorized();

        var roles = (await _users.GetRolesAsync(user)).ToArray();
        var token = await _tokens.CreateTokenAsync(user, cancellationToken);

        IReadOnlyList<Guid>? assignedVehicleIds = null;
        if (user.TenantId.HasValue && user.DriverId.HasValue)
        {
            assignedVehicleIds = await _db.Vehicles.AsNoTracking().IgnoreQueryFilters()
                .Where(v => v.TenantId == user.TenantId.Value && v.AssignedDriverId == user.DriverId.Value)
                .OrderBy(v => v.PlateNumber)
                .Select(v => v.Id)
                .ToListAsync(cancellationToken);
        }

        return Ok(new LoginResponse(
            token.AccessToken,
            token.ExpiresAtUtc,
            roles,
            user.TenantId,
            user.DriverId,
            user.PersonId,
            assignedVehicleIds));
    }
}
