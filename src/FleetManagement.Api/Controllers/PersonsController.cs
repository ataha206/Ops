using FleetManagement.Application.Abstractions;
using FleetManagement.Domain.Entities;
using FleetManagement.Domain.Enums;
using FleetManagement.Infrastructure.Identity;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/persons")]
public sealed class PersonsController : ControllerBase
{
    private readonly FleetDbContext _db;
    private readonly ITenantContext _tenant;

    public PersonsController(FleetDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public sealed record PersonDto(
        Guid Id,
        string FirstName,
        string LastName,
        string? Phone,
        string? Email,
        PersonKind Kind,
        string? Notes,
        bool IsActive,
        DateTime CreatedAtUtc);

    public sealed record UpsertPersonRequest(
        string FirstName,
        string LastName,
        string? Phone,
        string? Email,
        PersonKind Kind,
        string? Notes,
        bool IsActive);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PersonDto>>> List(
        CancellationToken cancellationToken,
        [FromQuery] bool excludeLinkedDrivers = false,
        [FromQuery] Guid? includePersonIdForDriver = null)
    {
        var query = _db.Persons.AsNoTracking().AsQueryable();

        if (excludeLinkedDrivers)
        {
            var linkedIdsQuery = _db.Drivers.AsNoTracking()
                .Where(d => d.PersonId != null)
                .Select(d => d.PersonId!.Value);

            if (includePersonIdForDriver is { } keepId)
                query = query.Where(p => !linkedIdsQuery.Contains(p.Id) || p.Id == keepId);
            else
                query = query.Where(p => !linkedIdsQuery.Contains(p.Id));
        }

        var items = await query
            .OrderBy(p => p.LastName)
            .ThenBy(p => p.FirstName)
            .Select(p => new PersonDto(
                p.Id,
                p.FirstName,
                p.LastName,
                p.Phone,
                p.Email,
                p.Kind,
                p.Notes,
                p.IsActive,
                p.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PersonDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var p = await _db.Persons.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (p == null)
            return NotFound();

        return Ok(new PersonDto(
            p.Id,
            p.FirstName,
            p.LastName,
            p.Phone,
            p.Email,
            p.Kind,
            p.Notes,
            p.IsActive,
            p.CreatedAtUtc));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPost]
    public async Task<ActionResult<PersonDto>> Create([FromBody] UpsertPersonRequest request, CancellationToken cancellationToken)
    {
        var p = new Person
        {
            Id = Guid.NewGuid(),
            TenantId = _tenant.TenantId!.Value,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
            Kind = request.Kind,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            IsActive = request.IsActive,
            CreatedAtUtc = DateTime.UtcNow
        };

        _db.Persons.Add(p);
        await _db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(Get), new { id = p.Id }, new PersonDto(
            p.Id,
            p.FirstName,
            p.LastName,
            p.Phone,
            p.Email,
            p.Kind,
            p.Notes,
            p.IsActive,
            p.CreatedAtUtc));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PersonDto>> Update(Guid id, [FromBody] UpsertPersonRequest request, CancellationToken cancellationToken)
    {
        var p = await _db.Persons.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (p == null)
            return NotFound();

        p.FirstName = request.FirstName.Trim();
        p.LastName = request.LastName.Trim();
        p.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        p.Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        p.Kind = request.Kind;
        p.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        p.IsActive = request.IsActive;

        await _db.SaveChangesAsync(cancellationToken);

        await _db.Drivers
            .Where(dr => dr.PersonId == id)
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(dr => dr.FirstName, p.FirstName)
                    .SetProperty(dr => dr.LastName, p.LastName)
                    .SetProperty(dr => dr.Phone, p.Phone)
                    .SetProperty(dr => dr.Email, p.Email),
                cancellationToken);

        return Ok(new PersonDto(
            p.Id,
            p.FirstName,
            p.LastName,
            p.Phone,
            p.Email,
            p.Kind,
            p.Notes,
            p.IsActive,
            p.CreatedAtUtc));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var p = await _db.Persons.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (p == null)
            return NotFound();

        var linkedDriver = await _db.Drivers.AsNoTracking().AnyAsync(d => d.PersonId == id, cancellationToken);
        if (linkedDriver)
        {
            return Conflict(
                "Cannot delete this person because they are linked to a fleet driver. Remove the driver profile first.");
        }

        await _db.FleetJobs
            .Where(j => j.PersonId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(j => j.PersonId, (Guid?)null), cancellationToken);

        await _db.Incidents
            .Where(i => i.PersonId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.PersonId, (Guid?)null), cancellationToken);

        await _db.Set<ApplicationUser>()
            .Where(u => u.PersonId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.PersonId, (Guid?)null), cancellationToken);

        _db.Persons.Remove(p);
        await _db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    public sealed record PersonTrackPointDto(
        double Latitude,
        double Longitude,
        DateTime RecordedAtUtc,
        int? SpeedKph,
        double? HeadingDegrees);

    public sealed record PersonPlaybackMarkerDto(
        DateTime AtUtc,
        string Kind,
        string Title,
        string? Subtitle,
        double? Latitude,
        double? Longitude);

    [HttpGet("{personId:guid}/track")]
    public async Task<ActionResult<IReadOnlyList<PersonTrackPointDto>>> GetTrack(
        Guid personId,
        [FromQuery] DateTime fromUtc,
        [FromQuery] DateTime toUtc,
        CancellationToken cancellationToken)
    {
        if (toUtc <= fromUtc)
            return BadRequest("toUtc must be after fromUtc.");
        if ((toUtc - fromUtc).TotalDays > 31)
            return BadRequest("Range must not exceed 31 days.");

        var exists = await _db.Persons.AsNoTracking().AnyAsync(p => p.Id == personId, cancellationToken);
        if (!exists)
            return NotFound();

        var points = await _db.PersonGpsTrackPoints.AsNoTracking()
            .Where(p => p.PersonId == personId && p.RecordedAtUtc >= fromUtc && p.RecordedAtUtc <= toUtc)
            .OrderBy(p => p.RecordedAtUtc)
            .Select(p => new PersonTrackPointDto(
                p.Latitude,
                p.Longitude,
                p.RecordedAtUtc,
                p.SpeedKph,
                p.HeadingDegrees))
            .ToListAsync(cancellationToken);

        return Ok(points);
    }

    /// <summary>Reserved for trip-based pins; persons use raw GPS only for now.</summary>
    [HttpGet("{personId:guid}/playback-markers")]
    public async Task<ActionResult<IReadOnlyList<PersonPlaybackMarkerDto>>> GetPlaybackMarkers(
        Guid personId,
        [FromQuery] DateTime fromUtc,
        [FromQuery] DateTime toUtc,
        CancellationToken cancellationToken)
    {
        if (toUtc <= fromUtc)
            return BadRequest("toUtc must be after fromUtc.");
        if ((toUtc - fromUtc).TotalDays > 31)
            return BadRequest("Range must not exceed 31 days.");

        var exists = await _db.Persons.AsNoTracking().AnyAsync(p => p.Id == personId, cancellationToken);
        if (!exists)
            return NotFound();

        return Ok(Array.Empty<PersonPlaybackMarkerDto>());
    }
}
