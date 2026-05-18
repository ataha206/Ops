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
[Route("api/tenant/jobs")]
public sealed class FleetJobsController : ControllerBase
{
    private readonly FleetDbContext _db;
    private readonly ITenantContext _tenant;

    public FleetJobsController(FleetDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public sealed record FleetJobDto(
        Guid Id,
        string Title,
        string? Description,
        Guid? VehicleId,
        Guid? DriverId,
        Guid? PersonId,
        FleetJobStatus Status,
        DateTime? ScheduledAtUtc,
        DateTime? DeadlineAtUtc,
        DateTime? CompletedAtUtc,
        DateTime CreatedAtUtc);

    public sealed record UpsertFleetJobRequest(
        string Title,
        string? Description,
        Guid? VehicleId,
        Guid? DriverId,
        Guid? PersonId,
        FleetJobStatus Status,
        DateTime? ScheduledAtUtc,
        DateTime? DeadlineAtUtc);

    public sealed record FleetJobActivityDto(
        Guid Id,
        int Type,
        DateTime OccurredAtUtc,
        double? Latitude,
        double? Longitude,
        int? PreviousStatus,
        int? NewStatus,
        string? NoteText,
        string? MediaUrl,
        string? MediaMimeType,
        string? OriginalFileName);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<FleetJobDto>>> List(CancellationToken cancellationToken)
    {
        var items = await _db.FleetJobs
            .AsNoTracking()
            .OrderByDescending(j => j.CreatedAtUtc)
            .Select(j => new FleetJobDto(
                j.Id,
                j.Title,
                j.Description,
                j.VehicleId,
                j.DriverId,
                j.PersonId,
                j.Status,
                j.ScheduledAtUtc,
                j.DeadlineAtUtc,
                j.CompletedAtUtc,
                j.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<FleetJobDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var j = await _db.FleetJobs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (j == null)
            return NotFound();

        return Ok(new FleetJobDto(
            j.Id,
            j.Title,
            j.Description,
            j.VehicleId,
            j.DriverId,
            j.PersonId,
            j.Status,
            j.ScheduledAtUtc,
            j.DeadlineAtUtc,
            j.CompletedAtUtc,
            j.CreatedAtUtc));
    }

    [HttpGet("{id:guid}/activities")]
    public async Task<ActionResult<IReadOnlyList<FleetJobActivityDto>>> ListActivities(
        Guid id,
        CancellationToken cancellationToken)
    {
        var exists = await _db.FleetJobs.AsNoTracking()
            .AnyAsync(j => j.Id == id, cancellationToken);
        if (!exists)
            return NotFound();

        var items = await _db.FleetJobActivities.AsNoTracking()
            .Where(a => a.FleetJobId == id)
            .OrderBy(a => a.OccurredAtUtc)
            .Select(a => new FleetJobActivityDto(
                a.Id,
                (int)a.Type,
                a.OccurredAtUtc,
                a.Latitude,
                a.Longitude,
                a.PreviousStatus.HasValue ? (int)a.PreviousStatus.Value : null,
                a.NewStatus.HasValue ? (int)a.NewStatus.Value : null,
                a.NoteText,
                a.MediaUrl,
                a.MediaMimeType,
                a.OriginalFileName))
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPost]
    public async Task<ActionResult<FleetJobDto>> Create([FromBody] UpsertFleetJobRequest request, CancellationToken cancellationToken)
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

        var j = new FleetJob
        {
            Id = Guid.NewGuid(),
            TenantId = _tenant.TenantId!.Value,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            VehicleId = request.VehicleId,
            DriverId = request.DriverId,
            PersonId = request.PersonId,
            Status = request.Status,
            ScheduledAtUtc = request.ScheduledAtUtc,
            DeadlineAtUtc = request.DeadlineAtUtc,
            CompletedAtUtc = request.Status == FleetJobStatus.Completed ? DateTime.UtcNow : null,
            CreatedAtUtc = DateTime.UtcNow
        };

        _db.FleetJobs.Add(j);
        await _db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(Get), new { id = j.Id }, new FleetJobDto(
            j.Id,
            j.Title,
            j.Description,
            j.VehicleId,
            j.DriverId,
            j.PersonId,
            j.Status,
            j.ScheduledAtUtc,
            j.DeadlineAtUtc,
            j.CompletedAtUtc,
            j.CreatedAtUtc));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<FleetJobDto>> Update(Guid id, [FromBody] UpsertFleetJobRequest request, CancellationToken cancellationToken)
    {
        var j = await _db.FleetJobs.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (j == null)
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

        j.Title = request.Title.Trim();
        j.Description = request.Description?.Trim();
        j.VehicleId = request.VehicleId;
        j.DriverId = request.DriverId;
        j.PersonId = request.PersonId;
        j.ScheduledAtUtc = request.ScheduledAtUtc;
        j.DeadlineAtUtc = request.DeadlineAtUtc;

        var wasCompleted = j.Status == FleetJobStatus.Completed;
        j.Status = request.Status;
        var nowCompleted = request.Status == FleetJobStatus.Completed;
        if (!wasCompleted && nowCompleted)
            j.CompletedAtUtc = DateTime.UtcNow;
        else if (wasCompleted && !nowCompleted)
            j.CompletedAtUtc = null;

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new FleetJobDto(
            j.Id,
            j.Title,
            j.Description,
            j.VehicleId,
            j.DriverId,
            j.PersonId,
            j.Status,
            j.ScheduledAtUtc,
            j.DeadlineAtUtc,
            j.CompletedAtUtc,
            j.CreatedAtUtc));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var j = await _db.FleetJobs.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (j == null)
            return NotFound();

        _db.FleetJobs.Remove(j);
        await _db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
