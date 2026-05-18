using FleetManagement.Application.Abstractions;
using FleetManagement.Domain.Entities;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/insurance-companies")]
public sealed class TenantInsuranceCompaniesController : ControllerBase
{
    private readonly FleetDbContext _db;
    private readonly ITenantContext _tenant;

    public TenantInsuranceCompaniesController(FleetDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public sealed record InsuranceCompanyDto(Guid Id, string Name, bool IsActive, int SortOrder);

    public sealed record UpsertInsuranceCompanyRequest(string Name, bool IsActive, int SortOrder);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<InsuranceCompanyDto>>> List(CancellationToken cancellationToken)
    {
        var items = await _db.TenantInsuranceCompanies.AsNoTracking()
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Name)
            .Select(x => new InsuranceCompanyDto(x.Id, x.Name, x.IsActive, x.SortOrder))
            .ToListAsync(cancellationToken);
        return Ok(items);
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPost]
    public async Task<ActionResult<InsuranceCompanyDto>> Create(
        [FromBody] UpsertInsuranceCompanyRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest("Name is required.");
        var e = new TenantInsuranceCompany
        {
            Id = Guid.NewGuid(),
            TenantId = _tenant.TenantId!.Value,
            Name = request.Name.Trim(),
            IsActive = request.IsActive,
            SortOrder = request.SortOrder,
            CreatedAtUtc = DateTime.UtcNow,
        };
        _db.TenantInsuranceCompanies.Add(e);
        await _db.SaveChangesAsync(cancellationToken);
        return Ok(new InsuranceCompanyDto(e.Id, e.Name, e.IsActive, e.SortOrder));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<InsuranceCompanyDto>> Update(
        Guid id,
        [FromBody] UpsertInsuranceCompanyRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest("Name is required.");
        var e = await _db.TenantInsuranceCompanies.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (e == null)
            return NotFound();
        e.Name = request.Name.Trim();
        e.IsActive = request.IsActive;
        e.SortOrder = request.SortOrder;
        await _db.SaveChangesAsync(cancellationToken);
        return Ok(new InsuranceCompanyDto(e.Id, e.Name, e.IsActive, e.SortOrder));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var e = await _db.TenantInsuranceCompanies.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (e == null)
            return NotFound();
        await _db.Vehicles
            .Where(v => v.TenantInsuranceCompanyId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.TenantInsuranceCompanyId, (Guid?)null), cancellationToken);
        _db.TenantInsuranceCompanies.Remove(e);
        await _db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
