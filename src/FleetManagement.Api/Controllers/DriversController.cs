using FleetManagement.Application.Abstractions;
using FleetManagement.Domain.Entities;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/drivers")]
public sealed class DriversController : ControllerBase
{
    private readonly FleetDbContext _db;
    private readonly ITenantContext _tenant;

    public DriversController(FleetDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public sealed record DriverDto(
        Guid Id,
        Guid? PersonId,
        string FirstName,
        string LastName,
        string? NationalId,
        string? LicenseNumber,
        DateTime? LicenseExpiryUtc,
        Guid? LicenseClassListItemId,
        Guid? PermittedVehicleClassListItemId,
        string? Phone,
        string? Email,
        bool IsActive,
        decimal? SafetyScore,
        decimal? StarRating,
        int ViolationCount,
        DateTime CreatedAtUtc);

    public sealed record UpsertDriverRequest(
        Guid? PersonId,
        string? NationalId,
        string? LicenseNumber,
        DateTime? LicenseExpiryUtc,
        Guid? LicenseClassListItemId,
        Guid? PermittedVehicleClassListItemId,
        bool IsActive,
        decimal? SafetyScore = null,
        decimal? StarRating = null,
        int ViolationCount = 0);

    private static DriverDto ToDto(Driver d) => new DriverDto(
        d.Id,
        d.PersonId,
        d.FirstName,
        d.LastName,
        d.NationalId,
        d.LicenseNumber,
        d.LicenseExpiryUtc,
        d.LicenseClassListItemId,
        d.PermittedVehicleClassListItemId,
        d.Phone,
        d.Email,
        d.IsActive,
        d.SafetyScore,
        d.StarRating,
        d.ViolationCount,
        d.CreatedAtUtc);

    private static void ApplyPersonSnapshotToDriver(Driver d, Person p)
    {
        d.FirstName = p.FirstName;
        d.LastName = p.LastName;
        d.Phone = p.Phone;
        d.Email = p.Email;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DriverDto>>> List(CancellationToken cancellationToken)
    {
        var items = await _db.Drivers
            .AsNoTracking()
            .OrderBy(d => d.LastName)
            .ThenBy(d => d.FirstName)
            .Select(d => new DriverDto(
                d.Id,
                d.PersonId,
                d.FirstName,
                d.LastName,
                d.NationalId,
                d.LicenseNumber,
                d.LicenseExpiryUtc,
                d.LicenseClassListItemId,
                d.PermittedVehicleClassListItemId,
                d.Phone,
                d.Email,
                d.IsActive,
                d.SafetyScore,
                d.StarRating,
                d.ViolationCount,
                d.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DriverDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var d = await _db.Drivers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (d == null)
            return NotFound();

        return Ok(ToDto(d));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPost]
    public async Task<ActionResult<DriverDto>> Create(
        [FromBody] UpsertDriverRequest request,
        CancellationToken cancellationToken)
    {
        if (request.PersonId is not { } personId)
            return BadRequest("personId is required. Create the person first, then add fleet-driver details here.");

        var person = await _db.Persons.FirstOrDefaultAsync(p => p.Id == personId, cancellationToken);
        if (person == null)
            return BadRequest("Person not found.");

        var taken = await _db.Drivers.AnyAsync(d => d.PersonId == personId, cancellationToken);
        if (taken)
            return BadRequest("This person already has a driver profile.");

        var d = new Driver
        {
            Id = Guid.NewGuid(),
            TenantId = _tenant.TenantId!.Value,
            PersonId = personId,
            NationalId = string.IsNullOrWhiteSpace(request.NationalId) ? null : request.NationalId.Trim(),
            LicenseNumber = request.LicenseNumber?.Trim(),
            LicenseExpiryUtc = request.LicenseExpiryUtc,
            LicenseClassListItemId = request.LicenseClassListItemId,
            PermittedVehicleClassListItemId = request.PermittedVehicleClassListItemId,
            IsActive = request.IsActive,
            SafetyScore = request.SafetyScore,
            StarRating = request.StarRating,
            ViolationCount = Math.Max(0, request.ViolationCount),
            CreatedAtUtc = DateTime.UtcNow
        };
        ApplyPersonSnapshotToDriver(d, person);

        _db.Drivers.Add(d);
        await _db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(Get), new { id = d.Id }, ToDto(d));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<DriverDto>> Update(
        Guid id,
        [FromBody] UpsertDriverRequest request,
        CancellationToken cancellationToken)
    {
        var d = await _db.Drivers.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (d == null)
            return NotFound();

        if (d.PersonId is { } pid)
        {
            var person = await _db.Persons.FirstOrDefaultAsync(p => p.Id == pid, cancellationToken);
            if (person != null)
                ApplyPersonSnapshotToDriver(d, person);
        }

        d.NationalId = string.IsNullOrWhiteSpace(request.NationalId) ? null : request.NationalId.Trim();
        d.LicenseNumber = request.LicenseNumber?.Trim();
        d.LicenseExpiryUtc = request.LicenseExpiryUtc;
        d.LicenseClassListItemId = request.LicenseClassListItemId;
        d.PermittedVehicleClassListItemId = request.PermittedVehicleClassListItemId;
        d.IsActive = request.IsActive;
        d.SafetyScore = request.SafetyScore;
        d.StarRating = request.StarRating;
        d.ViolationCount = Math.Max(0, request.ViolationCount);

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(ToDto(d));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var d = await _db.Drivers.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (d == null)
            return NotFound();

        await _db.Vehicles
            .Where(v => v.AssignedDriverId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.AssignedDriverId, (Guid?)null), cancellationToken);

        await _db.FleetJobActivities
            .Where(a => a.DriverId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.DriverId, (Guid?)null), cancellationToken);

        await _db.FleetJobs
            .Where(j => j.DriverId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(j => j.DriverId, (Guid?)null), cancellationToken);

        await _db.DriverBehaviorAlerts
            .Where(x => x.DriverId == id)
            .ExecuteDeleteAsync(cancellationToken);

        await _db.DriverBehaviorDailySummaries
            .Where(x => x.DriverId == id)
            .ExecuteDeleteAsync(cancellationToken);

        _db.Drivers.Remove(d);
        await _db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
