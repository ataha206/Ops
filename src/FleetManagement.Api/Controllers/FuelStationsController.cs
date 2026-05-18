using FleetManagement.Application.Abstractions;
using FleetManagement.Domain.Entities;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/fuel-stations")]
public sealed class FuelStationsController : ControllerBase
{
    private readonly FleetDbContext _db;
    private readonly ITenantContext _tenant;

    public FuelStationsController(FleetDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public sealed record FuelStationRowDto(
        Guid Id,
        string Name,
        string? Address,
        string? Notes,
        bool IsActive,
        DateTime CreatedAtUtc);

    public sealed record UpsertFuelStationRequest(
        string Name,
        string? Address,
        string? Notes,
        bool IsActive);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<FuelStationRowDto>>> List(CancellationToken cancellationToken)
    {
        var items = await _db.FuelStations
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .Select(s => new FuelStationRowDto(s.Id, s.Name, s.Address, s.Notes, s.IsActive, s.CreatedAtUtc))
            .ToListAsync(cancellationToken);
        return Ok(items);
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPost]
    public async Task<ActionResult<FuelStationRowDto>> Create(
        [FromBody] UpsertFuelStationRequest request,
        CancellationToken cancellationToken)
    {
        var tenantId = _tenant.TenantId!.Value;
        var s = new FuelStation
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = request.Name.Trim(),
            Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim(),
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            IsActive = request.IsActive,
            CreatedAtUtc = DateTime.UtcNow,
        };
        _db.FuelStations.Add(s);
        await _db.SaveChangesAsync(cancellationToken);
        return Ok(new FuelStationRowDto(s.Id, s.Name, s.Address, s.Notes, s.IsActive, s.CreatedAtUtc));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<FuelStationRowDto>> Update(
        Guid id,
        [FromBody] UpsertFuelStationRequest request,
        CancellationToken cancellationToken)
    {
        var s = await _db.FuelStations.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (s == null) return NotFound();

        s.Name = request.Name.Trim();
        s.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        s.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        s.IsActive = request.IsActive;
        await _db.SaveChangesAsync(cancellationToken);
        return Ok(new FuelStationRowDto(s.Id, s.Name, s.Address, s.Notes, s.IsActive, s.CreatedAtUtc));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var s = await _db.FuelStations.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (s == null) return NotFound();

        var inUse = await _db.FuelLogs.AnyAsync(f => f.FuelStationId == id, cancellationToken);
        if (inUse)
            return BadRequest("Station is linked to fuel logs; unlink or remove logs first.");

        _db.FuelStations.Remove(s);
        await _db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
