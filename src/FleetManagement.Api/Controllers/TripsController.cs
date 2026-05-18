using FleetManagement.Api.Services;
using FleetManagement.Application.Abstractions;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/trips")]
public sealed class TripsController : ControllerBase
{
    private const int MaxRangeDays = 31;

    private readonly FleetDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TripProcessingService _trips;
    private readonly TripTimelineService _timeline;

    public TripsController(FleetDbContext db, ITenantContext tenant, TripProcessingService trips, TripTimelineService timeline)
    {
        _db = db;
        _tenant = tenant;
        _trips = trips;
        _timeline = timeline;
    }

    public sealed record TripRowDto(
        Guid Id,
        Guid VehicleId,
        string PlateNumber,
        DateTime StartedAtUtc,
        DateTime EndedAtUtc,
        double StartLatitude,
        double StartLongitude,
        double EndLatitude,
        double EndLongitude,
        double DistanceKm,
        int DurationSeconds,
        int IdleSeconds,
        int? MaxSpeedKph,
        int PointCount);

    /// <summary>vehicleIds: comma-separated; omit = all tenant vehicles.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TripRowDto>>> GetTrips(
        [FromQuery] DateTime fromUtc,
        [FromQuery] DateTime toUtc,
        [FromQuery] string? vehicleIds,
        CancellationToken cancellationToken = default)
    {
        if (_tenant.TenantId is not { } tenantId)
            return Unauthorized();

        if (toUtc <= fromUtc)
            return BadRequest("toUtc must be after fromUtc.");
        if ((toUtc - fromUtc).TotalDays > MaxRangeDays)
            return BadRequest($"Range must not exceed {MaxRangeDays} days.");

        HashSet<Guid>? filter = null;
        if (!string.IsNullOrWhiteSpace(vehicleIds))
        {
            filter = new HashSet<Guid>();
            foreach (var part in vehicleIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (Guid.TryParse(part, out var g))
                    filter.Add(g);
            }
            if (filter.Count == 0)
                filter = null;
        }

        var vehicleQuery = _db.Vehicles.AsNoTracking().Select(v => new { v.Id, v.PlateNumber });
        if (filter != null)
            vehicleQuery = vehicleQuery.Where(v => filter.Contains(v.Id));

        var vehicles = await vehicleQuery.ToListAsync(cancellationToken);
        if (filter != null)
        {
            var found = vehicles.Select(v => v.Id).ToHashSet();
            foreach (var id in filter)
            {
                if (!found.Contains(id))
                    return BadRequest($"Vehicle {id} was not found.");
            }
        }

        var vidList = vehicles.Select(v => v.Id).ToList();
        if (vidList.Count == 0)
            return Ok(Array.Empty<TripRowDto>());

        var dtos = await (
            from t in _db.VehicleTrips.AsNoTracking()
            join v in _db.Vehicles.AsNoTracking() on t.VehicleId equals v.Id
            where vidList.Contains(t.VehicleId)
                  && t.StartedAtUtc < toUtc
                  && t.EndedAtUtc > fromUtc
            orderby t.StartedAtUtc descending
            select new TripRowDto(
                t.Id,
                t.VehicleId,
                v.PlateNumber,
                t.StartedAtUtc,
                t.EndedAtUtc,
                t.StartLatitude,
                t.StartLongitude,
                t.EndLatitude,
                t.EndLongitude,
                t.DistanceKm,
                t.DurationSeconds,
                t.IdleSeconds,
                t.MaxSpeedKph,
                t.PointCount)).ToListAsync(cancellationToken);

        return Ok(dtos);
    }

    /// <summary>Activity timeline (driving, idle, geofence crosses, alerts) for one trip — Samsara-style.</summary>
    [HttpGet("{tripId:guid}/timeline")]
    public async Task<ActionResult<TripTimelineService.TripTimelineResponseDto>> GetTripTimeline(
        Guid tripId,
        CancellationToken cancellationToken)
    {
        if (_tenant.TenantId is not { } tenantId)
            return Unauthorized();

        var result = await _timeline.BuildAsync(tripId, tenantId, cancellationToken);
        if (result == null)
            return NotFound();
        return Ok(result);
    }

    /// <summary>Recomputes trips from GPS for the time range (replaces overlapping stored rows).</summary>
    [Authorize(Policy = "TenantAdmin")]
    [HttpPost("rebuild")]
    public async Task<ActionResult> Rebuild(
        [FromQuery] DateTime fromUtc,
        [FromQuery] DateTime toUtc,
        [FromQuery] Guid? vehicleId,
        CancellationToken cancellationToken = default)
    {
        if (_tenant.TenantId is not { } tenantId)
            return Unauthorized();

        if (toUtc <= fromUtc)
            return BadRequest("toUtc must be after fromUtc.");
        if ((toUtc - fromUtc).TotalDays > MaxRangeDays)
            return BadRequest($"Range must not exceed {MaxRangeDays} days.");

        if (vehicleId is { } vid)
        {
            var ok = await _db.Vehicles.AsNoTracking().AnyAsync(v => v.Id == vid, cancellationToken);
            if (!ok)
                return NotFound();
            await _trips.RebuildTripsForVehicleAsync(vid, tenantId, fromUtc, toUtc, cancellationToken);
        }
        else
            await _trips.RebuildForAllVehiclesInTenantAsync(tenantId, fromUtc, toUtc, cancellationToken);

        return NoContent();
    }
}
