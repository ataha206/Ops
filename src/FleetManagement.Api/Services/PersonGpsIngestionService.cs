using FleetManagement.Api.Geofencing;
using FleetManagement.Api.Telematics;
using FleetManagement.Domain.Entities;
using FleetManagement.Domain.Enums;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Services;

/// <summary>Stores GPS samples for a <see cref="Person"/> (mobile field app). No vehicle alert rules.</summary>
public sealed class PersonGpsIngestionService
{
    public async Task<int> IngestAsync(
        FleetDbContext db,
        Person person,
        IReadOnlyList<TeltonikaGpsRecord> points,
        CancellationToken cancellationToken)
    {
        if (points.Count == 0)
            return 0;

        var latest = points.OrderByDescending(p => p.RecordedAtUtc).First();

        var geofences = await db.Geofences.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(g => g.TenantId == person.TenantId && g.IsActive)
            .OrderBy(g => g.Name)
            .ToListAsync(cancellationToken);

        var ringList = new List<(Guid Id, List<GeofencePolygon.LatLng> Ring)>();
        foreach (var g in geofences)
        {
            if (GeofencePolygon.TryParseRing(g.PolygonJson, out var ring, out _))
                ringList.Add((g.Id, ring));
        }

        person.InsideGeofenceId = GeofencePolygon.FirstContainingFence(
            latest.Latitude, latest.Longitude, ringList);

        var spd = latest.SpeedKph ?? 0;
        if (spd > 0)
            person.IdleSinceUtc = null;
        else
            person.IdleSinceUtc ??= latest.RecordedAtUtc;

        if (latest.BatteryPercent.HasValue)
            person.LastBatteryPercent = latest.BatteryPercent;

        foreach (var p in points)
        {
            db.PersonGpsTrackPoints.Add(new PersonGpsTrackPoint
            {
                Id = Guid.NewGuid(),
                TenantId = person.TenantId,
                PersonId = person.Id,
                Latitude = p.Latitude,
                Longitude = p.Longitude,
                RecordedAtUtc = p.RecordedAtUtc,
                SpeedKph = p.SpeedKph,
                HeadingDegrees = p.HeadingDegrees,
            });
        }

        person.LastLatitude = latest.Latitude;
        person.LastLongitude = latest.Longitude;
        person.LastGpsAtUtc = latest.RecordedAtUtc;
        person.LastSpeedKph = latest.SpeedKph;
        person.LastHeadingDegrees = latest.HeadingDegrees;
        person.LiveState = latest.SpeedKph is > 0
            ? VehicleLiveState.Active
            : VehicleLiveState.Idle;

        await db.SaveChangesAsync(cancellationToken);
        return points.Count;
    }
}
