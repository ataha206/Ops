using FleetManagement.Api.Telemetry;
using FleetManagement.Domain.Entities;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FleetManagement.Api.Services;

public sealed class TripProcessingService
{
    private readonly FleetDbContext _db;
    private readonly TripEngineOptions _engine;

    public TripProcessingService(FleetDbContext db, IOptions<TripEngineOptions> options)
    {
        _db = db;
        _engine = options.Value;
    }

    public async Task RebuildTripsForVehicleAsync(
        Guid vehicleId,
        Guid tenantId,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken cancellationToken = default)
    {
        if (toUtc <= fromUtc)
            return;

        var vehicle = await _db.Vehicles.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == vehicleId && v.TenantId == tenantId, cancellationToken);
        if (vehicle == null)
            return;

        var toRemove = await _db.VehicleTrips.IgnoreQueryFilters()
            .Where(t =>
                t.VehicleId == vehicleId
                && t.TenantId == tenantId
                && t.StartedAtUtc < toUtc
                && t.EndedAtUtc > fromUtc)
            .ToListAsync(cancellationToken);
        if (toRemove.Count > 0)
            _db.RemoveRange(toRemove);

        var points = await _db.VehicleGpsTrackPoints.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(p => p.VehicleId == vehicleId && p.TenantId == tenantId
                                             && p.RecordedAtUtc >= fromUtc && p.RecordedAtUtc <= toUtc)
            .OrderBy(p => p.RecordedAtUtc)
            .Select(p => new { p.Latitude, p.Longitude, p.RecordedAtUtc, p.SpeedKph })
            .ToListAsync(cancellationToken);

        if (points.Count < 2)
        {
            await _db.SaveChangesAsync(cancellationToken);
            return;
        }

        var samples = points
            .Select(p => new StopPeriodDetector.GpsSample(
                vehicleId,
                vehicle.PlateNumber,
                p.Latitude,
                p.Longitude,
                p.RecordedAtUtc,
                p.SpeedKph))
            .ToList();

        var minStop = TimeSpan.FromMinutes(_engine.MinStopDurationMinutes);
        var idleMin = TimeSpan.FromMinutes(_engine.IdleInsideTripMinStopMinutes);

        var drafts = TripDetectionEngine.DetectTrips(
            samples,
            _engine.StopMaxSpeedKph,
            _engine.StopRadiusMeters,
            minStop,
            idleMin,
            _engine.MinTripDistanceKm,
            _engine.MinTripDurationSeconds,
            _engine.TripIdleMaxSpeedKph,
            _engine.TripIdleRadiusMeters);

        var now = DateTime.UtcNow;
        foreach (var d in drafts)
        {
            _db.VehicleTrips.Add(new VehicleTrip
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                VehicleId = d.VehicleId,
                StartedAtUtc = d.StartedAtUtc,
                EndedAtUtc = d.EndedAtUtc,
                StartLatitude = d.StartLatitude,
                StartLongitude = d.StartLongitude,
                EndLatitude = d.EndLatitude,
                EndLongitude = d.EndLongitude,
                DistanceKm = d.DistanceKm,
                DurationSeconds = d.DurationSeconds,
                IdleSeconds = d.IdleSeconds,
                MaxSpeedKph = d.MaxSpeedKph,
                PointCount = d.PointCount,
                CreatedAtUtc = now,
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task RebuildForAllVehiclesInTenantAsync(Guid tenantId, DateTime fromUtc, DateTime toUtc,
        CancellationToken cancellationToken = default)
    {
        var ids = await _db.Vehicles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(v => v.TenantId == tenantId)
            .Select(v => v.Id)
            .ToListAsync(cancellationToken);
        foreach (var id in ids)
            await RebuildTripsForVehicleAsync(id, tenantId, fromUtc, toUtc, cancellationToken);
    }

    public async Task RebuildRecentForAllTenantsAsync(int lookbackDays, CancellationToken cancellationToken = default)
    {
        var tenantIds = await _db.Tenants.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => t.IsActive)
            .Select(t => t.Id)
            .ToListAsync(cancellationToken);

        var to = DateTime.UtcNow;
        var from = to.AddDays(-lookbackDays);

        foreach (var tid in tenantIds)
            await RebuildForAllVehiclesInTenantAsync(tid, from, to, cancellationToken);
    }
}
