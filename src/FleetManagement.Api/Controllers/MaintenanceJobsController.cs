using FleetManagement.Application.Abstractions;
using FleetManagement.Domain.Entities;
using FleetManagement.Domain.Enums;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/maintenance")]
public sealed class MaintenanceJobsController : ControllerBase
{
    private readonly FleetDbContext _db;
    private readonly ITenantContext _tenant;

    public MaintenanceJobsController(FleetDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public sealed record MaintenanceJobDto(
        Guid Id,
        Guid VehicleId,
        string Title,
        MaintenanceType Type,
        int? OdometerKm,
        DateTime? ScheduledAtUtc,
        DateTime? CompletedAtUtc,
        string? Notes,
        MaintenanceJobStatus Status,
        DateTime CreatedAtUtc);

    public sealed record UpsertMaintenanceJobRequest(
        Guid VehicleId,
        string Title,
        MaintenanceType Type,
        int? OdometerKm,
        DateTime? ScheduledAtUtc,
        DateTime? CompletedAtUtc,
        string? Notes,
        MaintenanceJobStatus Status);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MaintenanceJobDto>>> List(CancellationToken cancellationToken)
    {
        var items = await _db.MaintenanceJobs
            .AsNoTracking()
            .OrderByDescending(m => m.ScheduledAtUtc ?? m.CreatedAtUtc)
            .Select(m => new MaintenanceJobDto(
                m.Id,
                m.VehicleId,
                m.Title,
                m.Type,
                m.OdometerKm,
                m.ScheduledAtUtc,
                m.CompletedAtUtc,
                m.Notes,
                m.Status,
                m.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<MaintenanceJobDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var m = await _db.MaintenanceJobs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (m == null)
            return NotFound();

        return Ok(new MaintenanceJobDto(
            m.Id,
            m.VehicleId,
            m.Title,
            m.Type,
            m.OdometerKm,
            m.ScheduledAtUtc,
            m.CompletedAtUtc,
            m.Notes,
            m.Status,
            m.CreatedAtUtc));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPost]
    public async Task<ActionResult<MaintenanceJobDto>> Create([FromBody] UpsertMaintenanceJobRequest request, CancellationToken cancellationToken)
    {
        if (!await _db.Vehicles.AnyAsync(v => v.Id == request.VehicleId, cancellationToken))
            return BadRequest("Vehicle was not found.");

        var m = new MaintenanceJob
        {
            Id = Guid.NewGuid(),
            TenantId = _tenant.TenantId!.Value,
            VehicleId = request.VehicleId,
            Title = request.Title.Trim(),
            Type = request.Type,
            OdometerKm = request.OdometerKm,
            ScheduledAtUtc = request.ScheduledAtUtc,
            CompletedAtUtc = request.CompletedAtUtc,
            Notes = request.Notes?.Trim(),
            Status = request.Status,
            CreatedAtUtc = DateTime.UtcNow
        };

        _db.MaintenanceJobs.Add(m);
        await _db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(Get), new { id = m.Id }, new MaintenanceJobDto(
            m.Id,
            m.VehicleId,
            m.Title,
            m.Type,
            m.OdometerKm,
            m.ScheduledAtUtc,
            m.CompletedAtUtc,
            m.Notes,
            m.Status,
            m.CreatedAtUtc));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<MaintenanceJobDto>> Update(Guid id, [FromBody] UpsertMaintenanceJobRequest request, CancellationToken cancellationToken)
    {
        var m = await _db.MaintenanceJobs.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (m == null)
            return NotFound();

        if (!await _db.Vehicles.AnyAsync(v => v.Id == request.VehicleId, cancellationToken))
            return BadRequest("Vehicle was not found.");

        m.VehicleId = request.VehicleId;
        m.Title = request.Title.Trim();
        m.Type = request.Type;
        m.OdometerKm = request.OdometerKm;
        m.ScheduledAtUtc = request.ScheduledAtUtc;
        m.CompletedAtUtc = request.CompletedAtUtc;
        m.Notes = request.Notes?.Trim();
        m.Status = request.Status;

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new MaintenanceJobDto(
            m.Id,
            m.VehicleId,
            m.Title,
            m.Type,
            m.OdometerKm,
            m.ScheduledAtUtc,
            m.CompletedAtUtc,
            m.Notes,
            m.Status,
            m.CreatedAtUtc));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var m = await _db.MaintenanceJobs.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (m == null)
            return NotFound();

        _db.MaintenanceJobs.Remove(m);
        await _db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
