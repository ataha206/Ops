using FleetManagement.Api.Alerts;
using FleetManagement.Api.Geofencing;
using FleetManagement.Api.Telematics;
using FleetManagement.Domain.Entities;
using FleetManagement.Domain.Enums;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Services;

/// <summary>Stores GPS samples on a vehicle and updates live state (shared by Teltonika TCP and driver mobile telemetry).</summary>
public sealed class VehicleGpsIngestionService
{
    public async Task<int> IngestAsync(
        FleetDbContext db,
        FleetAlertEvaluationService alerts,
        Vehicle vehicle,
        IReadOnlyList<TeltonikaGpsRecord> points,
        CancellationToken cancellationToken)
    {
        if (points.Count == 0)
            return 0;

        var latest = points.OrderByDescending(p => p.RecordedAtUtc).First();
        var previousInside = vehicle.InsideGeofenceId;

        var geofences = await db.Geofences.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(g => g.TenantId == vehicle.TenantId && g.IsActive)
            .OrderBy(g => g.Name)
            .ToListAsync(cancellationToken);

        var ringList = new List<(Guid Id, List<GeofencePolygon.LatLng> Ring)>();
        foreach (var g in geofences)
        {
            if (GeofencePolygon.TryParseRing(g.PolygonJson, out var ring, out _))
                ringList.Add((g.Id, ring));
        }

        vehicle.InsideGeofenceId = GeofencePolygon.FirstContainingFence(
            latest.Latitude, latest.Longitude, ringList);

        var spd = latest.SpeedKph ?? 0;
        if (spd > 0)
            vehicle.IdleSinceUtc = null;
        else
            vehicle.IdleSinceUtc ??= latest.RecordedAtUtc;

        if (latest.BatteryPercent.HasValue)
            vehicle.LastBatteryPercent = latest.BatteryPercent;

        foreach (var p in points)
        {
            db.VehicleGpsTrackPoints.Add(new VehicleGpsTrackPoint
            {
                Id = Guid.NewGuid(),
                TenantId = vehicle.TenantId,
                VehicleId = vehicle.Id,
                Latitude = p.Latitude,
                Longitude = p.Longitude,
                RecordedAtUtc = p.RecordedAtUtc,
                SpeedKph = p.SpeedKph,
                HeadingDegrees = p.HeadingDegrees,
            });
        }

        vehicle.LastLatitude = latest.Latitude;
        vehicle.LastLongitude = latest.Longitude;
        vehicle.LastGpsAtUtc = latest.RecordedAtUtc;
        vehicle.LastSpeedKph = latest.SpeedKph;
        vehicle.LastHeadingDegrees = latest.HeadingDegrees;
        vehicle.LiveState = latest.SpeedKph is > 0
            ? VehicleLiveState.Active
            : VehicleLiveState.Idle;

        await alerts.EvaluateAfterGpsAsync(db, vehicle, latest, previousInside, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return points.Count;
    }
}
