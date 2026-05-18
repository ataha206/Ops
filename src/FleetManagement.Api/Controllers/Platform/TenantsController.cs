using FleetManagement.Application.Security;
using FleetManagement.Domain.Entities;
using FleetManagement.Domain.Enums;
using FleetManagement.Infrastructure.Identity;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers.Platform;

[Authorize(Policy = "Platform")]
[ApiController]
[Route("api/platform/tenants")]
public sealed class TenantsController : ControllerBase
{
    private readonly FleetDbContext _db;
    private readonly UserManager<ApplicationUser> _users;

    public TenantsController(FleetDbContext db, UserManager<ApplicationUser> users)
    {
        _db = db;
        _users = users;
    }

    public sealed record TenantListItemDto(
        Guid Id,
        string Name,
        string Slug,
        bool IsActive,
        SubscriptionPlan SubscriptionPlan,
        string? ContactEmail,
        DateTime CreatedAtUtc);

    public sealed record CreateTenantRequest(
        string Name,
        string Slug,
        string? ContactEmail,
        string AdminEmail,
        string AdminPassword,
        SubscriptionPlan SubscriptionPlan);

    public sealed record UpdateTenantRequest(
        string? Name,
        bool? IsActive,
        SubscriptionPlan? SubscriptionPlan,
        string? ContactEmail);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TenantListItemDto>>> List(CancellationToken cancellationToken)
    {
        var items = await _db.Tenants
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => new TenantListItemDto(
                t.Id,
                t.Name,
                t.Slug,
                t.IsActive,
                t.SubscriptionPlan,
                t.ContactEmail,
                t.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    [HttpPost]
    public async Task<ActionResult<TenantListItemDto>> Create([FromBody] CreateTenantRequest request, CancellationToken cancellationToken)
    {
        var slug = request.Slug.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(slug))
            return BadRequest(new { message = "Slug is required." });

        if (await _db.Tenants.AnyAsync(t => t.Slug == slug, cancellationToken))
            return Conflict(new { message = "This slug is already used. Choose another." });

        var adminEmail = request.AdminEmail.Trim();
        if (await _users.FindByEmailAsync(adminEmail) != null)
            return Conflict(new { message = "This admin email is already registered. Use a different email." });

        var tenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Slug = slug,
            ContactEmail = string.IsNullOrWhiteSpace(request.ContactEmail) ? null : request.ContactEmail.Trim(),
            SubscriptionPlan = request.SubscriptionPlan,
            IsActive = true,
            CurrencyCode = "ILS",
            CurrencySymbol = "₪",
            CreatedAtUtc = DateTime.UtcNow
        };

        _db.Tenants.Add(tenant);
        await _db.SaveChangesAsync(cancellationToken);

        var admin = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = adminEmail,
            Email = adminEmail,
            EmailConfirmed = true,
            FullName = "Tenant Administrator",
            TenantId = tenant.Id
        };

        var createResult = await _users.CreateAsync(admin, request.AdminPassword);
        if (!createResult.Succeeded)
        {
            _db.Tenants.Remove(tenant);
            await _db.SaveChangesAsync(cancellationToken);
            var desc = string.Join(" ", createResult.Errors.Select(e => e.Description));
            return BadRequest(new { message = string.IsNullOrWhiteSpace(desc) ? "Could not create admin user." : desc, errors = createResult.Errors.Select(e => e.Description) });
        }

        var roleResult = await _users.AddToRoleAsync(admin, AppRoles.TenantAdmin);
        if (!roleResult.Succeeded)
        {
            await _users.DeleteAsync(admin);
            _db.Tenants.Remove(tenant);
            await _db.SaveChangesAsync(cancellationToken);
            var desc = string.Join(" ", roleResult.Errors.Select(e => e.Description));
            return BadRequest(new { message = string.IsNullOrWhiteSpace(desc) ? "Could not assign tenant admin role." : desc, errors = roleResult.Errors.Select(e => e.Description) });
        }

        return Created($"/api/platform/tenants/{tenant.Id}", new TenantListItemDto(
            tenant.Id,
            tenant.Name,
            tenant.Slug,
            tenant.IsActive,
            tenant.SubscriptionPlan,
            tenant.ContactEmail,
            tenant.CreatedAtUtc));
    }

    [HttpPatch("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateTenantRequest request, CancellationToken cancellationToken)
    {
        var tenant = await _db.Tenants.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (tenant == null)
            return NotFound();

        if (request.Name != null)
            tenant.Name = request.Name.Trim();
        if (request.IsActive.HasValue)
            tenant.IsActive = request.IsActive.Value;
        if (request.SubscriptionPlan.HasValue)
            tenant.SubscriptionPlan = request.SubscriptionPlan.Value;
        if (request.ContactEmail != null)
            tenant.ContactEmail = string.IsNullOrWhiteSpace(request.ContactEmail) ? null : request.ContactEmail.Trim();

        await _db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
