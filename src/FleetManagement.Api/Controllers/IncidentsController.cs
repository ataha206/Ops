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
[Route("api/tenant/incidents")]
public sealed class IncidentsController : ControllerBase
{
    private readonly FleetDbContext _db;
    private readonly ITenantContext _tenant;

    public IncidentsController(FleetDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public sealed record IncidentDto(
        Guid Id,
        Guid? VehicleId,
        Guid? DriverId,
        Guid? PersonId,
        string Title,
        string? Description,
        IncidentSeverity Severity,
        DateTime OccurredAtUtc,
        DateTime CreatedAtUtc);

    public sealed record UpsertIncidentRequest(
        Guid? VehicleId,
        Guid? DriverId,
        Guid? PersonId,
        string Title,
        string? Description,
        IncidentSeverity Severity,
        DateTime OccurredAtUtc);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<IncidentDto>>> List(CancellationToken cancellationToken)
    {
        var items = await _db.Incidents
            .AsNoTracking()
            .OrderByDescending(i => i.OccurredAtUtc)
            .Select(i => new IncidentDto(
                i.Id,
                i.VehicleId,
                i.DriverId,
                i.PersonId,
                i.Title,
                i.Description,
                i.Severity,
                i.OccurredAtUtc,
                i.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<IncidentDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var i = await _db.Incidents.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (i == null)
            return NotFound();

        return Ok(new IncidentDto(
            i.Id,
            i.VehicleId,
            i.DriverId,
            i.PersonId,
            i.Title,
            i.Description,
            i.Severity,
            i.OccurredAtUtc,
            i.CreatedAtUtc));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPost]
    public async Task<ActionResult<IncidentDto>> Create([FromBody] UpsertIncidentRequest request, CancellationToken cancellationToken)
    {
        if (request.VehicleId.HasValue &&
            !await _db.Vehicles.AnyAsync(v => v.Id == request.VehicleId.Value, cancellationToken))
            return BadRequest("Vehicle was not found.");
        if (request.DriverId.HasValue &&
            !await _db.Drivers.AnyAsync(d => d.Id == request.DriverId.Value, cancellationToken))
            return BadRequest("Driver was not found.");
        if (request.PersonId.HasValue &&
            !await _db.Persons.AnyAsync(p => p.Id == request.PersonId.Value, cancellationToken))
            return BadRequest("Person was not found.");

        var i = new Incident
        {
            Id = Guid.NewGuid(),
            TenantId = _tenant.TenantId!.Value,
            VehicleId = request.VehicleId,
            DriverId = request.DriverId,
            PersonId = request.PersonId,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            Severity = request.Severity,
            OccurredAtUtc = request.OccurredAtUtc,
            CreatedAtUtc = DateTime.UtcNow
        };

        _db.Incidents.Add(i);
        await _db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(Get), new { id = i.Id }, new IncidentDto(
            i.Id,
            i.VehicleId,
            i.DriverId,
            i.PersonId,
            i.Title,
            i.Description,
            i.Severity,
            i.OccurredAtUtc,
            i.CreatedAtUtc));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<IncidentDto>> Update(Guid id, [FromBody] UpsertIncidentRequest request, CancellationToken cancellationToken)
    {
        var i = await _db.Incidents.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (i == null)
            return NotFound();

        if (request.VehicleId.HasValue &&
            !await _db.Vehicles.AnyAsync(v => v.Id == request.VehicleId.Value, cancellationToken))
            return BadRequest("Vehicle was not found.");
        if (request.DriverId.HasValue &&
            !await _db.Drivers.AnyAsync(d => d.Id == request.DriverId.Value, cancellationToken))
            return BadRequest("Driver was not found.");
        if (request.PersonId.HasValue &&
            !await _db.Persons.AnyAsync(p => p.Id == request.PersonId.Value, cancellationToken))
            return BadRequest("Person was not found.");

        i.VehicleId = request.VehicleId;
        i.DriverId = request.DriverId;
        i.PersonId = request.PersonId;
        i.Title = request.Title.Trim();
        i.Description = request.Description?.Trim();
        i.Severity = request.Severity;
        i.OccurredAtUtc = request.OccurredAtUtc;

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new IncidentDto(
            i.Id,
            i.VehicleId,
            i.DriverId,
            i.PersonId,
            i.Title,
            i.Description,
            i.Severity,
            i.OccurredAtUtc,
            i.CreatedAtUtc));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var i = await _db.Incidents.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (i == null)
            return NotFound();

        _db.Incidents.Remove(i);
        await _db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
