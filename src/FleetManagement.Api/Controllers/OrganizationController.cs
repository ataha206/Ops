using FleetManagement.Application.Abstractions;
using FleetManagement.Domain.Enums;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/organization")]
public sealed class OrganizationController : ControllerBase
{
    private readonly FleetDbContext _db;
    private readonly ITenantContext _tenant;

    public OrganizationController(FleetDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public sealed record OrganizationDto(
        Guid Id,
        string Name,
        string Slug,
        bool IsActive,
        SubscriptionPlan SubscriptionPlan,
        string? ContactEmail,
        string CurrencyCode,
        string? CurrencySymbol,
        string? SettingsJson,
        DateTime CreatedAtUtc);

    public sealed record UpdateOrganizationRequest(
        string? Name,
        string? ContactEmail,
        string? CurrencyCode,
        string? CurrencySymbol,
        string? SettingsJson);

    [HttpGet]
    public async Task<ActionResult<OrganizationDto>> Get(CancellationToken cancellationToken)
    {
        var id = _tenant.TenantId!.Value;
        var t = await _db.Tenants.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (t == null)
            return NotFound();

        return Ok(new OrganizationDto(
            t.Id,
            t.Name,
            t.Slug,
            t.IsActive,
            t.SubscriptionPlan,
            t.ContactEmail,
            t.CurrencyCode,
            t.CurrencySymbol,
            t.SettingsJson,
            t.CreatedAtUtc));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPatch]
    public async Task<IActionResult> Update([FromBody] UpdateOrganizationRequest request, CancellationToken cancellationToken)
    {
        var id = _tenant.TenantId!.Value;
        var t = await _db.Tenants.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (t == null)
            return NotFound();

        if (request.Name != null)
            t.Name = request.Name.Trim();
        if (request.ContactEmail != null)
            t.ContactEmail = string.IsNullOrWhiteSpace(request.ContactEmail) ? null : request.ContactEmail.Trim();
        if (request.CurrencyCode != null)
        {
            var c = request.CurrencyCode.Trim().ToUpperInvariant();
            t.CurrencyCode = c.Length == 3 ? c : t.CurrencyCode;
        }
        if (request.CurrencySymbol != null)
            t.CurrencySymbol = string.IsNullOrWhiteSpace(request.CurrencySymbol) ? null : request.CurrencySymbol.Trim();
        if (request.SettingsJson != null)
            t.SettingsJson = request.SettingsJson;

        await _db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
