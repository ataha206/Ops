using FleetManagement.Api.Geofencing;
using FleetManagement.Api.Telemetry;
using FleetManagement.Domain.Entities;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FleetManagement.Api.Services;

/// <summary>Builds a Samsara-style activity timeline for one stored trip from GPS, geofences, and alerts.</summary>
public sealed class TripTimelineService
{
    private readonly FleetDbContext _db;
    private readonly TripEngineOptions _engine;

    public TripTimelineService(FleetDbContext db, IOptions<TripEngineOptions> options)
    {
        _db = db;
        _engine = options.Value;
    }

    public sealed record TripTimelineHeaderDto(
        Guid Id,
        Guid VehicleId,
        string PlateNumber,
        DateTime StartedAtUtc,
        DateTime EndedAtUtc,
        double DistanceKm,
        int DurationSeconds,
        int IdleSeconds,
        int? MaxSpeedKph,
        int PointCount);

    public sealed record TripTimelineItemDto(
        string Kind,
        DateTime AtUtc,
        DateTime? EndUtc,
        string Title,
        string? Subtitle,
        double? Latitude,
        double? Longitude,
        int? DurationSeconds,
        string? Detail);

    public sealed record TripTimelineResponseDto(TripTimelineHeaderDto Trip, IReadOnlyList<TripTimelineItemDto> Items);

    public async Task<TripTimelineResponseDto?> BuildAsync(Guid tripId, Guid tenantId, CancellationToken ct = default)
    {
        var trip = await (
            from t in _db.VehicleTrips.AsNoTracking()
            join v in _db.Vehicles.AsNoTracking() on t.VehicleId equals v.Id
            where t.Id == tripId && t.TenantId == tenantId
            select new { Trip = t, v.PlateNumber }
        ).FirstOrDefaultAsync(ct);

        if (trip == null)
            return null;

        var t0 = trip.Trip.StartedAtUtc;
        var t1 = trip.Trip.EndedAtUtc;
        var vid = trip.Trip.VehicleId;

        var points = await _db.VehicleGpsTrackPoints.AsNoTracking()
            .Where(p => p.VehicleId == vid && p.TenantId == tenantId
                && p.RecordedAtUtc >= t0 && p.RecordedAtUtc <= t1)
            .OrderBy(p => p.RecordedAtUtc)
            .Select(p => new { p.Latitude, p.Longitude, p.RecordedAtUtc, p.SpeedKph })
            .ToListAsync(ct);

        if (points.Count == 0)
        {
            var header = ToHeader(trip.Trip, trip.PlateNumber);
            return new TripTimelineResponseDto(header, new[]
            {
                new TripTimelineItemDto("start", t0, null, "Trip start", null, trip.Trip.StartLatitude, trip.Trip.StartLongitude, null, null),
                new TripTimelineItemDto("stop", t1, null, "Trip end", null, trip.Trip.EndLatitude, trip.Trip.EndLongitude, null, null),
            });
        }

        var samples = points
            .Select(p => new StopPeriodDetector.GpsSample(
                vid,
                trip.PlateNumber,
                p.Latitude,
                p.Longitude,
                p.RecordedAtUtc,
                p.SpeedKph))
            .ToList();

        var rawItems = new List<TripTimelineItemDto>();

        rawItems.Add(new TripTimelineItemDto(
            "start",
            t0,
            null,
            "Start",
            trip.PlateNumber,
            trip.Trip.StartLatitude,
            trip.Trip.StartLongitude,
            null,
            null));

        var idleMin = TimeSpan.FromMinutes(_engine.IdleInsideTripMinStopMinutes);
        var stops = StopPeriodDetector.DetectStops(
            samples,
            _engine.TripIdleMaxSpeedKph,
            _engine.TripIdleRadiusMeters,
            idleMin);

        var idles = stops
            .Where(s => s.EndedAtUtc > t0 && s.StartedAtUtc < t1)
            .Select(s => new
            {
                Start = s.StartedAtUtc < t0 ? t0 : s.StartedAtUtc,
                End = s.EndedAtUtc > t1 ? t1 : s.EndedAtUtc,
                s.Latitude,
                s.Longitude,
                s.DurationSeconds,
                s.MaxRadiusMeters
            })
            .Where(x => x.End > x.Start)
            .OrderBy(x => x.Start)
            .ToList();

        DateTime cursor = t0;
        foreach (var id in idles)
        {
            if (id.Start > cursor.AddSeconds(15))
            {
                var (lat0, lon0) = NearestPoint(samples, cursor);
                var (lat1, lon1) = NearestPoint(samples, id.Start);
                var driveSec = (int)Math.Clamp((id.Start - cursor).TotalSeconds, 0, int.MaxValue);
                rawItems.Add(new TripTimelineItemDto(
                    "driving",
                    cursor,
                    id.Start,
                    "Driving",
                    FormatDuration(driveSec),
                    lat0,
                    lon0,
                    driveSec,
                    null));
            }

            var idleSec = (int)Math.Clamp((id.End - id.Start).TotalSeconds, 0, int.MaxValue);
            rawItems.Add(new TripTimelineItemDto(
                "idle",
                id.Start,
                id.End,
                "Idle / stop",
                $"{FormatDuration(idleSec)} · ~{id.MaxRadiusMeters:0} m radius",
                id.Latitude,
                id.Longitude,
                idleSec,
                null));

            cursor = id.End > cursor ? id.End : cursor;
        }

        if (cursor < t1.AddSeconds(-15))
        {
            var (lat0, lon0) = NearestPoint(samples, cursor);
            var driveSec = (int)Math.Clamp((t1 - cursor).TotalSeconds, 0, int.MaxValue);
            rawItems.Add(new TripTimelineItemDto(
                "driving",
                cursor,
                t1,
                "Driving",
                FormatDuration(driveSec),
                lat0,
                lon0,
                driveSec,
                null));
        }

        await AppendGeofenceTransitionsAsync(tenantId, samples, rawItems, ct);
        await AppendFleetAlertsAsync(tenantId, vid, t0, t1, rawItems, ct);
        await AppendBehaviorAlertsAsync(tenantId, vid, t0, t1, rawItems, ct);

        rawItems.Add(new TripTimelineItemDto(
            "stop",
            t1,
            null,
            "Arrival",
            FormatDistanceKm(trip.Trip.DistanceKm),
            trip.Trip.EndLatitude,
            trip.Trip.EndLongitude,
            null,
            $"{trip.Trip.PointCount} GPS points"));

        var kindRank = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["start"] = 0,
            ["driving"] = 1,
            ["idle"] = 2,
            ["geofence_exit"] = 3,
            ["geofence_enter"] = 4,
            ["alert"] = 5,
            ["behavior"] = 6,
            ["stop"] = 100,
        };

        var sorted = rawItems
            .OrderBy(x => x.AtUtc)
            .ThenBy(x => kindRank.GetValueOrDefault(x.Kind, 50))
            .ToList();

        return new TripTimelineResponseDto(ToHeader(trip.Trip, trip.PlateNumber), sorted);
    }

    private static TripTimelineHeaderDto ToHeader(VehicleTrip t, string plate) => new(
        t.Id,
        t.VehicleId,
        plate,
        t.StartedAtUtc,
        t.EndedAtUtc,
        t.DistanceKm,
        t.DurationSeconds,
        t.IdleSeconds,
        t.MaxSpeedKph,
        t.PointCount);

    private static string FormatDuration(int seconds)
    {
        if (seconds < 60) return $"{seconds}s";
        var m = seconds / 60;
        if (m < 60) return $"{m} min";
        return $"{m / 60}h {m % 60}m";
    }

    private static string FormatDistanceKm(double km) => $"{km:0.###} km";

    private static (double Lat, double Lon) NearestPoint(List<StopPeriodDetector.GpsSample> samples, DateTime t)
    {
        StopPeriodDetector.GpsSample? best = null;
        var bestDelta = TimeSpan.MaxValue;
        foreach (var s in samples)
        {
            var d = (s.RecordedAtUtc - t).Duration();
            if (d < bestDelta)
            {
                bestDelta = d;
                best = s;
            }
        }

        return best == null ? (0, 0) : (best.Latitude, best.Longitude);
    }

    private async Task AppendGeofenceTransitionsAsync(
        Guid tenantId,
        List<StopPeriodDetector.GpsSample> samples,
        List<TripTimelineItemDto> items,
        CancellationToken ct)
    {
        var geos = await _db.Geofences.AsNoTracking()
            .Where(g => g.TenantId == tenantId && g.IsActive)
            .OrderBy(g => g.Name)
            .Select(g => new { g.Id, g.Name, g.PolygonJson })
            .ToListAsync(ct);

        var rings = new List<(Guid Id, string Name, List<GeofencePolygon.LatLng> Ring)>();
        foreach (var g in geos)
        {
            if (!GeofencePolygon.TryParseRing(g.PolygonJson, out var ring, out _) || ring.Count < 3)
                continue;
            rings.Add((g.Id, g.Name, ring));
        }

        if (rings.Count == 0)
            return;

        var forFence = rings.Select(r => (r.Id, r.Ring)).ToList();

        Guid? prev = null;
        foreach (var s in samples)
        {
            var inside = GeofencePolygon.FirstContainingFence(s.Latitude, s.Longitude, forFence);
            if (inside == prev)
                continue;
            if (prev is { } p && inside is { } n && p != n)
            {
                var pname = rings.FirstOrDefault(x => x.Id == p).Name ?? "Zone";
                var nname = rings.FirstOrDefault(x => x.Id == n).Name ?? "Zone";
                items.Add(new TripTimelineItemDto(
                    "geofence_exit",
                    s.RecordedAtUtc,
                    null,
                    $"Left · {pname}",
                    $"→ {nname}",
                    s.Latitude,
                    s.Longitude,
                    null,
                    null));
                items.Add(new TripTimelineItemDto(
                    "geofence_enter",
                    s.RecordedAtUtc,
                    null,
                    $"Entered · {nname}",
                    $"from {pname}",
                    s.Latitude,
                    s.Longitude,
                    null,
                    null));
            }
            else if (prev == null && inside != null)
            {
                var nname = rings.FirstOrDefault(x => x.Id == inside.Value).Name;
                items.Add(new TripTimelineItemDto(
                    "geofence_enter",
                    s.RecordedAtUtc,
                    null,
                    $"Entered · {nname}",
                    "Inside geofence",
                    s.Latitude,
                    s.Longitude,
                    null,
                    null));
            }
            else if (prev != null && inside == null)
            {
                var pname = rings.FirstOrDefault(x => x.Id == prev.Value).Name;
                items.Add(new TripTimelineItemDto(
                    "geofence_exit",
                    s.RecordedAtUtc,
                    null,
                    $"Left · {pname}",
                    "Outside geofences",
                    s.Latitude,
                    s.Longitude,
                    null,
                    null));
            }

            prev = inside;
        }
    }

    private async Task AppendFleetAlertsAsync(
        Guid tenantId,
        Guid vehicleId,
        DateTime t0,
        DateTime t1,
        List<TripTimelineItemDto> items,
        CancellationToken ct)
    {
        var list = await _db.FleetAlertEvents.AsNoTracking()
            .Where(e => e.TenantId == tenantId && e.VehicleId == vehicleId
                && e.FiredAtUtc >= t0 && e.FiredAtUtc <= t1)
            .Join(_db.FleetAlertRules.AsNoTracking(),
                e => e.RuleId,
                r => r.Id,
                (e, r) => new { e.FiredAtUtc, e.Title, e.Detail, r.Name })
            .OrderBy(x => x.FiredAtUtc)
            .ToListAsync(ct);

        foreach (var a in list)
        {
            items.Add(new TripTimelineItemDto(
                "alert",
                a.FiredAtUtc,
                null,
                a.Title,
                a.Name,
                null,
                null,
                null,
                a.Detail));
        }
    }

    private async Task AppendBehaviorAlertsAsync(
        Guid tenantId,
        Guid vehicleId,
        DateTime t0,
        DateTime t1,
        List<TripTimelineItemDto> items,
        CancellationToken ct)
    {
        var list = await _db.DriverBehaviorAlerts.AsNoTracking()
            .Where(e => e.TenantId == tenantId && e.VehicleId == vehicleId
                && e.OccurredAtUtc >= t0 && e.OccurredAtUtc <= t1)
            .OrderBy(e => e.OccurredAtUtc)
            .ToListAsync(ct);

        foreach (var e in list)
        {
            var typeLabel = e.AlertType.ToString();
            items.Add(new TripTimelineItemDto(
                "behavior",
                e.OccurredAtUtc,
                null,
                $"Driving event · {typeLabel}",
                e.SpeedKph is { } sk ? $"{sk} km/h" : null,
                null,
                null,
                null,
                e.MetricValue is { } mv ? $"Δ {mv:0.###}" : null));
        }
    }
}
