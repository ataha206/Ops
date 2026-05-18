using FleetManagement.Api.Services;
using FleetManagement.Application.Abstractions;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/vehicles")]
public sealed class VehicleTrackController : ControllerBase
{
    private const int MaxPlaybackMarkers = 300;

    private readonly FleetDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TripTimelineService _timeline;

    public VehicleTrackController(FleetDbContext db, ITenantContext tenant, TripTimelineService timeline)
    {
        _db = db;
        _tenant = tenant;
        _timeline = timeline;
    }

    public sealed record TrackPointDto(
        double Latitude,
        double Longitude,
        DateTime RecordedAtUtc,
        int? SpeedKph,
        double? HeadingDegrees);

    public sealed record VehiclePlaybackMarkerDto(
        DateTime AtUtc,
        string Kind,
        string Title,
        string? Subtitle,
        double? Latitude,
        double? Longitude);

    [HttpGet("{vehicleId:guid}/track")]
    public async Task<ActionResult<IReadOnlyList<TrackPointDto>>> GetTrack(
        Guid vehicleId,
        [FromQuery] DateTime fromUtc,
        [FromQuery] DateTime toUtc,
        CancellationToken cancellationToken)
    {
        if (toUtc <= fromUtc)
            return BadRequest("toUtc must be after fromUtc.");
        if ((toUtc - fromUtc).TotalDays > 31)
            return BadRequest("Range must not exceed 31 days.");

        var exists = await _db.Vehicles.AsNoTracking().AnyAsync(v => v.Id == vehicleId, cancellationToken);
        if (!exists)
            return NotFound();

        var points = await _db.VehicleGpsTrackPoints.AsNoTracking()
            .Where(p => p.VehicleId == vehicleId && p.RecordedAtUtc >= fromUtc && p.RecordedAtUtc <= toUtc)
            .OrderBy(p => p.RecordedAtUtc)
            .Select(p => new TrackPointDto(p.Latitude, p.Longitude, p.RecordedAtUtc, p.SpeedKph, p.HeadingDegrees))
            .ToListAsync(cancellationToken);

        return Ok(points);
    }

    /// <summary>
    /// Trip timeline pins (stops, idle, geofence, alerts) overlapping the GPS window — for map playback overlays.
    /// </summary>
    [HttpGet("{vehicleId:guid}/playback-markers")]
    public async Task<ActionResult<IReadOnlyList<VehiclePlaybackMarkerDto>>> GetPlaybackMarkers(
        Guid vehicleId,
        [FromQuery] DateTime fromUtc,
        [FromQuery] DateTime toUtc,
        CancellationToken cancellationToken)
    {
        if (toUtc <= fromUtc)
            return BadRequest("toUtc must be after fromUtc.");
        if ((toUtc - fromUtc).TotalDays > 31)
            return BadRequest("Range must not exceed 31 days.");

        var exists = await _db.Vehicles.AsNoTracking().AnyAsync(v => v.Id == vehicleId, cancellationToken);
        if (!exists)
            return NotFound();

        if (_tenant.TenantId is not { } tenantId)
            return Unauthorized();

        var tripIds = await _db.VehicleTrips.AsNoTracking()
            .Where(t =>
                t.VehicleId == vehicleId
                && t.StartedAtUtc <= toUtc
                && t.EndedAtUtc >= fromUtc)
            .OrderBy(t => t.StartedAtUtc)
            .Select(t => t.Id)
            .Take(40)
            .ToListAsync(cancellationToken);

        var markers = new List<VehiclePlaybackMarkerDto>();

        foreach (var tripId in tripIds)
        {
            if (markers.Count >= MaxPlaybackMarkers)
                break;

            var tl = await _timeline.BuildAsync(tripId, tenantId, cancellationToken);
            if (tl is null)
                continue;

            foreach (var item in tl.Items)
            {
                if (markers.Count >= MaxPlaybackMarkers)
                    break;

                if (item.AtUtc < fromUtc || item.AtUtc > toUtc)
                    continue;

                if (string.Equals(item.Kind, "driving", StringComparison.OrdinalIgnoreCase))
                    continue;

                markers.Add(new VehiclePlaybackMarkerDto(
                    item.AtUtc,
                    item.Kind,
                    item.Title,
                    item.Subtitle,
                    item.Latitude,
                    item.Longitude));
            }
        }

        markers.Sort((a, b) => a.AtUtc.CompareTo(b.AtUtc));

        return Ok(markers);
    }
}
