using FleetManagement.Application.Abstractions;
using FleetManagement.Application.Security;
using FleetManagement.Infrastructure.Identity;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantAdmin")]
[ApiController]
[Route("api/tenant/users")]
public sealed class TenantUsersController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly ITenantContext _tenant;
    private readonly FleetDbContext _db;

    public TenantUsersController(UserManager<ApplicationUser> users, ITenantContext tenant, FleetDbContext db)
    {
        _users = users;
        _tenant = tenant;
        _db = db;
    }

    public sealed record TenantUserDto(Guid Id, string Email, string? FullName, string[] Roles, Guid? DriverId, Guid? PersonId);

    public sealed record CreateTenantUserRequest(string Email, string Password, string? FullName, string Role, Guid? DriverId, Guid? PersonId);

    public sealed record SetUserDriverLinkRequest(Guid? DriverId);

    public sealed record SetUserPersonLinkRequest(Guid? PersonId);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TenantUserDto>>> List(CancellationToken cancellationToken)
    {
        var tenantId = _tenant.TenantId!.Value;

        var people = await _users.Users
            .AsNoTracking()
            .Where(u => u.TenantId == tenantId)
            .OrderBy(u => u.Email)
            .Select(u => new { u.Id, u.Email, u.FullName, u.DriverId, u.PersonId })
            .ToListAsync(cancellationToken);

        var results = new List<TenantUserDto>(people.Count);
        foreach (var p in people)
        {
            var user = await _users.FindByIdAsync(p.Id.ToString());
            if (user == null)
                continue;
            var roles = (await _users.GetRolesAsync(user)).ToArray();
            results.Add(new TenantUserDto(p.Id, p.Email ?? "", p.FullName, roles, p.DriverId, p.PersonId));
        }

        return Ok(results);
    }

    [HttpPost]
    public async Task<ActionResult<TenantUserDto>> Create([FromBody] CreateTenantUserRequest request, CancellationToken cancellationToken)
    {
        var tenantId = _tenant.TenantId!.Value;
        var role = request.Role.Trim();
        if (role != AppRoles.TenantAdmin && role != AppRoles.TenantMember)
            return BadRequest("Role must be TenantAdmin or TenantMember.");

        if (request.DriverId.HasValue &&
            !await _db.Drivers.AnyAsync(d => d.Id == request.DriverId.Value && d.TenantId == tenantId, cancellationToken))
            return BadRequest("Driver was not found in this tenant.");
        if (request.PersonId.HasValue &&
            !await _db.Persons.AnyAsync(p => p.Id == request.PersonId.Value && p.TenantId == tenantId, cancellationToken))
            return BadRequest("Person was not found in this tenant.");

        var email = request.Email.Trim();
        if (await _users.FindByEmailAsync(email) != null)
            return Conflict("Email already registered.");

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = request.FullName?.Trim(),
            TenantId = tenantId,
            DriverId = request.DriverId,
            PersonId = request.PersonId,
        };

        var create = await _users.CreateAsync(user, request.Password);
        if (!create.Succeeded)
            return BadRequest(new { errors = create.Errors.Select(e => e.Description) });

        var addRole = await _users.AddToRoleAsync(user, role);
        if (!addRole.Succeeded)
            return BadRequest(new { errors = addRole.Errors.Select(e => e.Description) });

        var roles = (await _users.GetRolesAsync(user)).ToArray();
        var dto = new TenantUserDto(user.Id, email, user.FullName, roles, user.DriverId, user.PersonId);
        return Created($"/api/tenant/users/{user.Id}", dto);
    }

    /// <summary>Link (or clear) a tenant user account to a <see cref="Domain.Entities.Driver"/> for the mobile driver app.</summary>
    [HttpPut("{id:guid}/driver-link")]
    public async Task<ActionResult<TenantUserDto>> SetDriverLink(
        Guid id,
        [FromBody] SetUserDriverLinkRequest request,
        CancellationToken cancellationToken)
    {
        var tenantId = _tenant.TenantId!.Value;
        var user = await _users.FindByIdAsync(id.ToString());
        if (user == null || user.TenantId != tenantId)
            return NotFound();

        if (request.DriverId.HasValue &&
            !await _db.Drivers.AnyAsync(d => d.Id == request.DriverId.Value && d.TenantId == tenantId, cancellationToken))
            return BadRequest("Driver was not found in this tenant.");

        user.DriverId = request.DriverId;
        var update = await _users.UpdateAsync(user);
        if (!update.Succeeded)
            return BadRequest(new { errors = update.Errors.Select(e => e.Description) });

        var roles = (await _users.GetRolesAsync(user)).ToArray();
        return Ok(new TenantUserDto(user.Id, user.Email ?? "", user.FullName, roles, user.DriverId, user.PersonId));
    }

    /// <summary>Link (or clear) a tenant user account to a <see cref="Domain.Entities.Person"/> for the mobile field app.</summary>
    [HttpPut("{id:guid}/person-link")]
    public async Task<ActionResult<TenantUserDto>> SetPersonLink(
        Guid id,
        [FromBody] SetUserPersonLinkRequest request,
        CancellationToken cancellationToken)
    {
        var tenantId = _tenant.TenantId!.Value;
        var user = await _users.FindByIdAsync(id.ToString());
        if (user == null || user.TenantId != tenantId)
            return NotFound();

        if (request.PersonId.HasValue &&
            !await _db.Persons.AnyAsync(p => p.Id == request.PersonId.Value && p.TenantId == tenantId, cancellationToken))
            return BadRequest("Person was not found in this tenant.");

        user.PersonId = request.PersonId;
        var update = await _users.UpdateAsync(user);
        if (!update.Succeeded)
            return BadRequest(new { errors = update.Errors.Select(e => e.Description) });

        var roles = (await _users.GetRolesAsync(user)).ToArray();
        return Ok(new TenantUserDto(user.Id, user.Email ?? "", user.FullName, roles, user.DriverId, user.PersonId));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        if (_tenant.UserId == id)
            return BadRequest("You cannot delete your own account.");

        var tenantId = _tenant.TenantId!.Value;
        var user = await _users.FindByIdAsync(id.ToString());
        if (user == null || user.TenantId != tenantId)
            return NotFound();

        var result = await _users.DeleteAsync(user);
        if (!result.Succeeded)
            return BadRequest(new { errors = result.Errors.Select(e => e.Description) });

        return NoContent();
    }
}
