using FleetManagement.Api.Telemetry;
using FleetManagement.Domain.Entities;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Services;

public sealed class DriverBehaviorProcessingService
{
    private readonly FleetDbContext _db;
    private readonly DriverBehaviorOptions _opt;

    public DriverBehaviorProcessingService(FleetDbContext db, Microsoft.Extensions.Options.IOptions<DriverBehaviorOptions> options)
    {
        _db = db;
        _opt = options.Value;
    }

    public async Task RebuildForTenantAsync(
        Guid tenantId,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken cancellationToken = default)
    {
        var from = fromUtc.Date;
        var toExclusive = toUtc.Date.AddDays(1);
        if (toExclusive <= from)
            return;

        var oldSummaries = await _db.DriverBehaviorDailySummaries.IgnoreQueryFilters()
            .Where(s => s.TenantId == tenantId && s.SummaryDateUtc >= from && s.SummaryDateUtc < toExclusive)
            .ToListAsync(cancellationToken);
        if (oldSummaries.Count > 0)
            _db.RemoveRange(oldSummaries);

        var oldAlerts = await _db.DriverBehaviorAlerts.IgnoreQueryFilters()
            .Where(a => a.TenantId == tenantId && a.OccurredAtUtc >= from && a.OccurredAtUtc < toExclusive)
            .ToListAsync(cancellationToken);
        if (oldAlerts.Count > 0)
            _db.RemoveRange(oldAlerts);

        var vehicles = await _db.Vehicles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(v => v.TenantId == tenantId && v.AssignedDriverId != null)
            .Select(v => new { v.Id, DriverId = v.AssignedDriverId!.Value })
            .ToListAsync(cancellationToken);

        var merged = new Dictionary<(Guid DriverId, DateTime Day), DayAccum>();

        for (var day = from; day < toExclusive; day = day.AddDays(1))
        {
            var next = day.AddDays(1);
            foreach (var ve in vehicles)
            {
                var points = await _db.VehicleGpsTrackPoints.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(p => p.VehicleId == ve.Id && p.RecordedAtUtc >= day && p.RecordedAtUtc < next)
                    .OrderBy(p => p.RecordedAtUtc)
                    .Select(p => new
                    {
                        p.Latitude,
                        p.Longitude,
                        p.RecordedAtUtc,
                        p.SpeedKph,
                        p.HeadingDegrees,
                    })
                    .ToListAsync(cancellationToken);

                if (points.Count < 2)
                    continue;

                var gps = points
                    .Select(p => new DriverBehaviorScoringEngine.GpsPoint(
                        p.Latitude,
                        p.Longitude,
                        p.RecordedAtUtc,
                        p.SpeedKph,
                        p.HeadingDegrees))
                    .ToList();

                var session = DriverBehaviorScoringEngine.AnalyzeSession(gps, _opt, ve.Id);
                var key = (ve.DriverId, day);
                if (!merged.TryGetValue(key, out var acc))
                {
                    acc = new DayAccum();
                    merged[key] = acc;
                }

                acc.Overspeed += session.OverspeedCount;
                acc.HarshBrake += session.HarshBrakingCount;
                acc.HarshAccel += session.HarshAccelerationCount;
                acc.SharpCorner += session.SharpCorneringCount;
                acc.ExcessIdleSec += session.ExcessiveIdleSeconds;
                acc.DistanceKm += session.DistanceKm;
                acc.DrivingSec += session.DrivingTimeSeconds;
                acc.Samples += session.GpsSampleCount;

                foreach (var ad in session.Alerts)
                    acc.AlertRows.Add((ad, ve.Id));
            }
        }

        var now = DateTime.UtcNow;
        foreach (var ((driverId, day), acc) in merged)
        {
            if (acc.Samples < 2)
                continue;

            var score = DriverBehaviorScoringEngine.ComputeDailyScore(
                acc.Overspeed,
                acc.HarshBrake,
                acc.HarshAccel,
                acc.SharpCorner,
                acc.ExcessIdleSec,
                _opt);

            _db.DriverBehaviorDailySummaries.Add(new DriverBehaviorDailySummary
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                DriverId = driverId,
                SummaryDateUtc = day,
                Score = score,
                OverspeedCount = acc.Overspeed,
                HarshBrakingCount = acc.HarshBrake,
                HarshAccelerationCount = acc.HarshAccel,
                SharpCorneringCount = acc.SharpCorner,
                ExcessiveIdleSeconds = acc.ExcessIdleSec,
                DistanceKm = Math.Round(acc.DistanceKm, 3),
                DrivingTimeSeconds = acc.DrivingSec,
                GpsSampleCount = acc.Samples,
                ComputedAtUtc = now,
            });

            foreach (var (ad, vehicleId) in acc.AlertRows)
            {
                _db.DriverBehaviorAlerts.Add(new DriverBehaviorAlert
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    DriverId = driverId,
                    VehicleId = vehicleId,
                    AlertType = ad.Type,
                    OccurredAtUtc = ad.OccurredAtUtc,
                    SpeedKph = ad.SpeedKph,
                    MetricValue = ad.MetricValue,
                });
            }
        }

        await UpdateDriverSafetyScoresAsync(tenantId, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task RebuildRecentForAllTenantsAsync(CancellationToken cancellationToken = default)
    {
        var tenantIds = await _db.Tenants.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => t.IsActive)
            .Select(t => t.Id)
            .ToListAsync(cancellationToken);

        var lastDay = DateTime.UtcNow.Date;
        var firstDay = lastDay.AddDays(-Math.Max(1, _opt.LookbackDays - 1));

        foreach (var tid in tenantIds)
            await RebuildForTenantAsync(tid, firstDay, lastDay, cancellationToken);
    }

    private async Task UpdateDriverSafetyScoresAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var since = DateTime.UtcNow.Date.AddDays(-28);
        var drivers = await _db.Drivers.IgnoreQueryFilters()
            .Where(d => d.TenantId == tenantId)
            .ToListAsync(cancellationToken);

        foreach (var d in drivers)
        {
            var scores = await _db.DriverBehaviorDailySummaries.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(s => s.TenantId == tenantId && s.DriverId == d.Id && s.SummaryDateUtc >= since)
                .Select(s => s.Score)
                .ToListAsync(cancellationToken);

            d.SafetyScore = scores.Count == 0 ? null : Math.Round((decimal)scores.Average(), 2);
        }
    }

    private sealed class DayAccum
    {
        public int Overspeed;
        public int HarshBrake;
        public int HarshAccel;
        public int SharpCorner;
        public int ExcessIdleSec;
        public double DistanceKm;
        public int DrivingSec;
        public int Samples;
        public List<(DriverBehaviorScoringEngine.AlertDraft Ad, Guid VehicleId)> AlertRows = new();
    }
}
