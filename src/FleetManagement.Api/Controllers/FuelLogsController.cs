using FleetManagement.Application.Abstractions;
using FleetManagement.Api.Services;
using FleetManagement.Domain.Entities;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/fuel")]
public sealed class FuelLogsController : ControllerBase
{
    private readonly FleetDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly FuelInsightsService _insights;

    public FuelLogsController(FleetDbContext db, ITenantContext tenant, FuelInsightsService insights)
    {
        _db = db;
        _tenant = tenant;
        _insights = insights;
    }

    public sealed record FuelLogDto(
        Guid Id,
        Guid VehicleId,
        string PlateNumber,
        decimal Liters,
        decimal Cost,
        decimal? PricePerLiter,
        int? OdometerKm,
        DateTime FilledAtUtc,
        string? StationName,
        Guid? FuelStationId,
        string? FuelStationName,
        Guid? FuelInvoiceId,
        string? FuelInvoiceNumber,
        string? Notes);

    public sealed record UpsertFuelLogRequest(
        Guid VehicleId,
        decimal Liters,
        decimal Cost,
        int? OdometerKm,
        DateTime FilledAtUtc,
        string? StationName,
        Guid? FuelStationId,
        Guid? FuelInvoiceId,
        string? Notes);

    /// <summary>Efficiency segments, spend rollup, and heuristic anomalies for fuel logs in range.</summary>
    [HttpGet("insights")]
    public async Task<ActionResult<FuelInsightsService.FuelInsightsDto>> Insights(
        [FromQuery] DateTime fromUtc,
        [FromQuery] DateTime toUtc,
        CancellationToken cancellationToken)
    {
        if (toUtc <= fromUtc)
            return BadRequest("toUtc must be after fromUtc.");
        if ((toUtc - fromUtc).TotalDays > 731)
            return BadRequest("Range must not exceed two years.");

        var dto = await _insights.BuildAsync(_db, fromUtc, toUtc, cancellationToken);
        return Ok(dto);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<FuelLogDto>>> List(CancellationToken cancellationToken)
    {
        var items = await (
                from f in _db.FuelLogs.AsNoTracking()
                join v in _db.Vehicles.AsNoTracking() on f.VehicleId equals v.Id
                join fs in _db.FuelStations.AsNoTracking() on f.FuelStationId equals fs.Id into fsG
                from fs in fsG.DefaultIfEmpty()
                join inv in _db.FuelInvoices.AsNoTracking() on f.FuelInvoiceId equals inv.Id into invG
                from inv in invG.DefaultIfEmpty()
                orderby f.FilledAtUtc descending
                select new FuelLogDto(
                    f.Id,
                    f.VehicleId,
                    v.PlateNumber,
                    f.Liters,
                    f.Cost,
                    f.Liters > 0 ? f.Cost / f.Liters : null,
                    f.OdometerKm,
                    f.FilledAtUtc,
                    f.StationName,
                    f.FuelStationId,
                    fs != null ? fs.Name : null,
                    f.FuelInvoiceId,
                    inv != null ? inv.InvoiceNumber : null,
                    f.Notes))
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<FuelLogDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var row = await (
                from f in _db.FuelLogs.AsNoTracking()
                join v in _db.Vehicles.AsNoTracking() on f.VehicleId equals v.Id
                join fs in _db.FuelStations.AsNoTracking() on f.FuelStationId equals fs.Id into fsG
                from fs in fsG.DefaultIfEmpty()
                join inv in _db.FuelInvoices.AsNoTracking() on f.FuelInvoiceId equals inv.Id into invG
                from inv in invG.DefaultIfEmpty()
                where f.Id == id
                select new FuelLogDto(
                    f.Id,
                    f.VehicleId,
                    v.PlateNumber,
                    f.Liters,
                    f.Cost,
                    f.Liters > 0 ? f.Cost / f.Liters : null,
                    f.OdometerKm,
                    f.FilledAtUtc,
                    f.StationName,
                    f.FuelStationId,
                    fs != null ? fs.Name : null,
                    f.FuelInvoiceId,
                    inv != null ? inv.InvoiceNumber : null,
                    f.Notes))
            .FirstOrDefaultAsync(cancellationToken);

        if (row == null)
            return NotFound();
        return Ok(row);
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPost]
    public async Task<ActionResult<FuelLogDto>> Create([FromBody] UpsertFuelLogRequest request, CancellationToken cancellationToken)
    {
        if (!await _db.Vehicles.AnyAsync(v => v.Id == request.VehicleId, cancellationToken))
            return BadRequest("Vehicle was not found.");
        if (request.FuelStationId.HasValue &&
            !await _db.FuelStations.AnyAsync(s => s.Id == request.FuelStationId.Value, cancellationToken))
            return BadRequest("Fuel station was not found.");
        if (request.FuelInvoiceId.HasValue &&
            !await _db.FuelInvoices.AnyAsync(i => i.Id == request.FuelInvoiceId.Value, cancellationToken))
            return BadRequest("Fuel invoice was not found.");

        var f = new FuelLog
        {
            Id = Guid.NewGuid(),
            TenantId = _tenant.TenantId!.Value,
            VehicleId = request.VehicleId,
            Liters = request.Liters,
            Cost = request.Cost,
            OdometerKm = request.OdometerKm,
            FilledAtUtc = request.FilledAtUtc,
            StationName = string.IsNullOrWhiteSpace(request.StationName) ? null : request.StationName.Trim(),
            FuelStationId = request.FuelStationId,
            FuelInvoiceId = request.FuelInvoiceId,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
        };

        _db.FuelLogs.Add(f);
        await _db.SaveChangesAsync(cancellationToken);

        var dto = await GetCreatedDto(f.Id, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = f.Id }, dto);
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<FuelLogDto>> Update(Guid id, [FromBody] UpsertFuelLogRequest request, CancellationToken cancellationToken)
    {
        var f = await _db.FuelLogs.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (f == null)
            return NotFound();

        if (!await _db.Vehicles.AnyAsync(v => v.Id == request.VehicleId, cancellationToken))
            return BadRequest("Vehicle was not found.");
        if (request.FuelStationId.HasValue &&
            !await _db.FuelStations.AnyAsync(s => s.Id == request.FuelStationId.Value, cancellationToken))
            return BadRequest("Fuel station was not found.");
        if (request.FuelInvoiceId.HasValue &&
            !await _db.FuelInvoices.AnyAsync(i => i.Id == request.FuelInvoiceId.Value, cancellationToken))
            return BadRequest("Fuel invoice was not found.");

        f.VehicleId = request.VehicleId;
        f.Liters = request.Liters;
        f.Cost = request.Cost;
        f.OdometerKm = request.OdometerKm;
        f.FilledAtUtc = request.FilledAtUtc;
        f.StationName = string.IsNullOrWhiteSpace(request.StationName) ? null : request.StationName.Trim();
        f.FuelStationId = request.FuelStationId;
        f.FuelInvoiceId = request.FuelInvoiceId;
        f.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();

        await _db.SaveChangesAsync(cancellationToken);

        return await GetCreatedDto(f.Id, cancellationToken);
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var f = await _db.FuelLogs.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (f == null)
            return NotFound();

        _db.FuelLogs.Remove(f);
        await _db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private async Task<FuelLogDto> GetCreatedDto(Guid id, CancellationToken cancellationToken)
    {
        var dto = await (
                from f in _db.FuelLogs.AsNoTracking()
                join v in _db.Vehicles.AsNoTracking() on f.VehicleId equals v.Id
                join fs in _db.FuelStations.AsNoTracking() on f.FuelStationId equals fs.Id into fsG
                from fs in fsG.DefaultIfEmpty()
                join inv in _db.FuelInvoices.AsNoTracking() on f.FuelInvoiceId equals inv.Id into invG
                from inv in invG.DefaultIfEmpty()
                where f.Id == id
                select new FuelLogDto(
                    f.Id,
                    f.VehicleId,
                    v.PlateNumber,
                    f.Liters,
                    f.Cost,
                    f.Liters > 0 ? f.Cost / f.Liters : null,
                    f.OdometerKm,
                    f.FilledAtUtc,
                    f.StationName,
                    f.FuelStationId,
                    fs != null ? fs.Name : null,
                    f.FuelInvoiceId,
                    inv != null ? inv.InvoiceNumber : null,
                    f.Notes))
            .FirstAsync(cancellationToken);

        return dto;
    }
}
