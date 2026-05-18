using FleetManagement.Api.Geofencing;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/geofencing")]
public sealed class GeofencingController : ControllerBase
{
    private const int MaxRangeDays = 31;
    private readonly FleetDbContext _db;

    public GeofencingController(FleetDbContext db) => _db = db;

    public sealed record LatLngDto(double Latitude, double Longitude);

    public sealed record TrackPointDto(
        double Latitude,
        double Longitude,
        DateTime RecordedAtUtc,
        int? SpeedKph);

    public sealed record GeofenceShapeDto(
        Guid Id,
        string Name,
        string? ColorHex,
        bool IsActive,
        IReadOnlyList<LatLngDto> Ring);

    /// <param name="SubjectKind"><c>vehicle</c> or <c>person</c>.</param>
    public sealed record StaySegmentDto(
        string SubjectKind,
        Guid SubjectId,
        string DisplayName,
        Guid? GeofenceId,
        string? GeofenceName,
        DateTime EnteredAtUtc,
        DateTime? ExitedAtUtc);

    /// <param name="SubjectKind"><c>vehicle</c> or <c>person</c>.</param>
    public sealed record NamedTrackDto(
        string SubjectKind,
        Guid SubjectId,
        string Label,
        IReadOnlyList<TrackPointDto> Points);

    public sealed record GeofencingReportDto(
        IReadOnlyList<GeofenceShapeDto> Geofences,
        IReadOnlyList<StaySegmentDto> Segments,
        IReadOnlyList<NamedTrackDto> Tracks);

    private sealed record Pt(
        string SubjectKind,
        Guid SubjectId,
        string DisplayName,
        double Lat,
        double Lng,
        DateTime RecordedAtUtc,
        int? SpeedKph);

    /// <summary>
    /// vehicleIds / personIds: comma-separated GUIDs; omit = all tenant vehicles / persons.
    /// </summary>
    [HttpGet("report")]
    public async Task<ActionResult<GeofencingReportDto>> Report(
        [FromQuery] DateTime fromUtc,
        [FromQuery] DateTime toUtc,
        [FromQuery] string? vehicleIds,
        [FromQuery] string? personIds,
        CancellationToken cancellationToken)
    {
        if (toUtc <= fromUtc)
            return BadRequest("toUtc must be after fromUtc.");
        if ((toUtc - fromUtc).TotalDays > MaxRangeDays)
            return BadRequest($"Range must not exceed {MaxRangeDays} days.");

        var vehicleFilter = ParseIdFilter(vehicleIds);
        var personFilter = ParseIdFilter(personIds);

        var geofenceRows = await _db.Geofences.AsNoTracking()
            .OrderBy(g => g.Name)
            .ToListAsync(cancellationToken);
        var shapes = new List<GeofenceShapeDto>();
        var fenceRings = new List<(Guid Id, string Name, List<GeofencePolygon.LatLng> Ring)>();
        foreach (var row in geofenceRows)
        {
            if (!GeofencePolygon.TryParseRing(row.PolygonJson, out var ring, out _))
                continue;
            shapes.Add(new GeofenceShapeDto(row.Id, row.Name, row.ColorHex, row.IsActive,
                ring.Select(p => new LatLngDto(p.Latitude, p.Longitude)).ToList()));
            if (row.IsActive)
                fenceRings.Add((row.Id, row.Name, ring));
        }

        var points = new List<Pt>();
        var tracks = new List<NamedTrackDto>();

        var vehicleQuery = _db.Vehicles.AsNoTracking().Select(v => new { v.Id, v.PlateNumber });
        if (vehicleFilter != null)
            vehicleQuery = vehicleQuery.Where(v => vehicleFilter.Contains(v.Id));
        var vehicles = await vehicleQuery.ToListAsync(cancellationToken);
        if (vehicleFilter != null)
        {
            var found = vehicles.Select(v => v.Id).ToHashSet();
            foreach (var id in vehicleFilter)
            {
                if (!found.Contains(id))
                    return BadRequest($"Vehicle {id} was not found.");
            }
        }

        if (vehicles.Count > 0)
        {
            var vidList = vehicles.Select(v => v.Id).ToList();
            var plateById = vehicles.ToDictionary(v => v.Id, v => v.PlateNumber);
            var rawPoints = await _db.VehicleGpsTrackPoints.AsNoTracking()
                .Where(p => vidList.Contains(p.VehicleId) && p.RecordedAtUtc >= fromUtc && p.RecordedAtUtc <= toUtc)
                .OrderBy(p => p.VehicleId).ThenBy(p => p.RecordedAtUtc)
                .Select(p => new { p.VehicleId, p.Latitude, p.Longitude, p.RecordedAtUtc, p.SpeedKph })
                .ToListAsync(cancellationToken);
            points.AddRange(rawPoints.Select(p =>
                new Pt("vehicle", p.VehicleId, plateById[p.VehicleId], p.Latitude, p.Longitude, p.RecordedAtUtc,
                    p.SpeedKph)));

            tracks.AddRange(rawPoints.GroupBy(p => p.VehicleId)
                .Select(g => new NamedTrackDto(
                    "vehicle",
                    g.Key,
                    plateById.GetValueOrDefault(g.Key, "?"),
                    g.Select(p => new TrackPointDto(p.Latitude, p.Longitude, p.RecordedAtUtc, p.SpeedKph)).ToList())));
        }

        var personQuery = _db.Persons.AsNoTracking()
            .Select(p => new { p.Id, Name = p.FirstName + " " + p.LastName });
        if (personFilter != null)
            personQuery = personQuery.Where(p => personFilter.Contains(p.Id));
        var persons = await personQuery.ToListAsync(cancellationToken);
        if (personFilter != null)
        {
            var found = persons.Select(p => p.Id).ToHashSet();
            foreach (var id in personFilter)
            {
                if (!found.Contains(id))
                    return BadRequest($"Person {id} was not found.");
            }
        }

        if (persons.Count > 0)
        {
            var pidList = persons.Select(p => p.Id).ToList();
            var nameById = persons.ToDictionary(p => p.Id, p => p.Name.Trim());
            var rawPoints = await _db.PersonGpsTrackPoints.AsNoTracking()
                .Where(p => pidList.Contains(p.PersonId) && p.RecordedAtUtc >= fromUtc && p.RecordedAtUtc <= toUtc)
                .OrderBy(p => p.PersonId).ThenBy(p => p.RecordedAtUtc)
                .Select(p => new { p.PersonId, p.Latitude, p.Longitude, p.RecordedAtUtc, p.SpeedKph })
                .ToListAsync(cancellationToken);
            points.AddRange(rawPoints.Select(p =>
                new Pt("person", p.PersonId, nameById[p.PersonId], p.Latitude, p.Longitude, p.RecordedAtUtc,
                    p.SpeedKph)));

            tracks.AddRange(rawPoints.GroupBy(p => p.PersonId)
                .Select(g => new NamedTrackDto(
                    "person",
                    g.Key,
                    nameById.GetValueOrDefault(g.Key, "?"),
                    g.Select(p => new TrackPointDto(p.Latitude, p.Longitude, p.RecordedAtUtc, p.SpeedKph)).ToList())));
        }

        var segments = BuildStaySegments(points, fenceRings);
        return Ok(new GeofencingReportDto(shapes, segments, tracks));
    }

    private static List<StaySegmentDto> BuildStaySegments(
        IReadOnlyList<Pt> points,
        IReadOnlyList<(Guid Id, string Name, List<GeofencePolygon.LatLng> Ring)> fenceRingsWithNames)
    {
        var fenceRings = fenceRingsWithNames.Select(f => (f.Id, f.Ring)).ToList();
        var nameByFence = fenceRingsWithNames.ToDictionary(f => f.Id, f => f.Name);
        string? Name(Guid? id) => id == null ? null : nameByFence.GetValueOrDefault(id.Value);

        var segments = new List<StaySegmentDto>();
        foreach (var group in points.GroupBy(p => (p.SubjectKind, p.SubjectId)))
        {
            var ordered = group.OrderBy(p => p.RecordedAtUtc).ToList();
            if (ordered.Count == 0) continue;
            var kind = ordered[0].SubjectKind;
            var sid = ordered[0].SubjectId;
            var label = ordered[0].DisplayName;

            Guid? Classify(Pt p) =>
                GeofencePolygon.FirstContainingFence(p.Lat, p.Lng, fenceRings);

            var segFence = Classify(ordered[0]);
            var segEnter = ordered[0].RecordedAtUtc;
            for (var i = 1; i < ordered.Count; i++)
            {
                var f = Classify(ordered[i]);
                if (f != segFence)
                {
                    var t = ordered[i].RecordedAtUtc;
                    segments.Add(new StaySegmentDto(kind, sid, label, segFence, Name(segFence), segEnter, t));
                    segFence = f;
                    segEnter = t;
                }
            }

            segments.Add(new StaySegmentDto(kind, sid, label, segFence, Name(segFence), segEnter, null));
        }

        return segments;
    }

    private static HashSet<Guid>? ParseIdFilter(string? csv)
    {
        if (string.IsNullOrWhiteSpace(csv))
            return null;
        var set = new HashSet<Guid>();
        foreach (var part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Guid.TryParse(part, out var g))
                set.Add(g);
        }

        return set.Count == 0 ? null : set;
    }
}
