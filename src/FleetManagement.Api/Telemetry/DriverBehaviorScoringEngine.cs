using FleetManagement.Domain.Enums;

namespace FleetManagement.Api.Telemetry;

/// <summary>Configuration for GPS-derived driver behavior scoring.</summary>
public sealed class DriverBehaviorOptions
{
    public const string SectionName = "DriverBehavior";

    public bool Enabled { get; set; } = true;

    /// <summary>Scheduled rebuild lookback (days) for all tenants.</summary>
    public int LookbackDays { get; set; } = 14;

    public int IntervalMinutes { get; set; } = 120;

    public int OverspeedLimitKph { get; set; } = 100;

    /// <summary>Longitudinal deceleration below this (m/s²) counts as harsh braking.</summary>
    public double HarshBrakingThresholdMetersPerSec2 { get; set; } = -3.6;

    /// <summary>Longitudinal acceleration above this (m/s²) counts as harsh acceleration.</summary>
    public double HarshAccelerationThresholdMetersPerSec2 { get; set; } = 2.9;

    /// <summary>Minimum ground speed (km/h) to consider cornering events.</summary>
    public int CorneringMinSpeedKph { get; set; } = 25;

    /// <summary>Heading change rate threshold (degrees / second).</summary>
    public double SharpCorneringYawDegPerSec { get; set; } = 12;

    public int IdleSpeedKph { get; set; } = 5;

    /// <summary>Continuous low-speed duration above this contributes to excessive idle (seconds).</summary>
    public int ExcessiveIdleGraceSeconds { get; set; } = 600;

    public int MaxGapSeconds { get; set; } = 180;

    /// <summary>Minimum seconds between counting two events of the same class (harsh brake, etc.).</summary>
    public int EventCooldownSeconds { get; set; } = 4;

    /// <summary>Minimum minutes between storing two alerts of the same type for one driver.</summary>
    public int AlertThrottleMinutes { get; set; } = 5;

    public double WeightOverspeed { get; set; } = 0.85;

    public double WeightHarshBrake { get; set; } = 2.2;

    public double WeightHarshAccel { get; set; } = 2.0;

    public double WeightSharpCorner { get; set; } = 1.3;

    /// <summary>Penalty per minute of excessive idle.</summary>
    public double WeightIdleMinute { get; set; } = 0.45;
}

public static class DriverBehaviorScoringEngine
{
    public readonly record struct GpsPoint(
        double Latitude,
        double Longitude,
        DateTime RecordedAtUtc,
        int? SpeedKph,
        double? HeadingDegrees);

    public readonly record struct SessionMetrics(
        int OverspeedCount,
        int HarshBrakingCount,
        int HarshAccelerationCount,
        int SharpCorneringCount,
        int ExcessiveIdleSeconds,
        double DistanceKm,
        int DrivingTimeSeconds,
        int GpsSampleCount,
        IReadOnlyList<AlertDraft> Alerts);

    public readonly record struct AlertDraft(
        DriverBehaviorAlertType Type,
        DateTime OccurredAtUtc,
        int? SpeedKph,
        double? MetricValue);

    public static int ComputeDailyScore(
        int overspeed,
        int harshBrake,
        int harshAccel,
        int sharpCorner,
        int excessiveIdleSeconds,
        DriverBehaviorOptions opt)
    {
        var idleMin = excessiveIdleSeconds / 60.0;
        var penalty =
            overspeed * opt.WeightOverspeed
            + harshBrake * opt.WeightHarshBrake
            + harshAccel * opt.WeightHarshAccel
            + sharpCorner * opt.WeightSharpCorner
            + idleMin * opt.WeightIdleMinute;

        var score = 100.0 - penalty;
        return (int)Math.Clamp(Math.Round(score), 0, 100);
    }

    public static SessionMetrics AnalyzeSession(
        IReadOnlyList<GpsPoint> ordered,
        DriverBehaviorOptions opt,
        Guid vehicleId /* for alerts context - not in metrics */)
    {
        _ = vehicleId;
        if (ordered.Count < 2)
            return new SessionMetrics(0, 0, 0, 0, 0, 0, 0, ordered.Count, Array.Empty<AlertDraft>());

        var overspeed = 0;
        var harshBr = 0;
        var harshAcc = 0;
        var sharp = 0;
        var excessIdleSec = 0;
        var distM = 0d;
        var drivingSec = 0;
        var inOverspeed = false;
        DateTime? lowSpeedRunStart = null;

        var lastEventAt = new Dictionary<DriverBehaviorAlertType, DateTime>();
        var alerts = new List<AlertDraft>();
        var lastBrake = DateTime.MinValue;
        var lastAccel = DateTime.MinValue;
        var lastSharp = DateTime.MinValue;

        bool CanEmit(DriverBehaviorAlertType t, DateTime at)
        {
            if (lastEventAt.TryGetValue(t, out var p) && (at - p).TotalMinutes < opt.AlertThrottleMinutes)
                return false;
            lastEventAt[t] = at;
            return true;
        }

        void TryEmit(DriverBehaviorAlertType t, DateTime at, int? speed, double? metric)
        {
            if (CanEmit(t, at))
                alerts.Add(new AlertDraft(t, at, speed, metric));
        }

        for (var i = 1; i < ordered.Count; i++)
        {
            var a = ordered[i - 1];
            var b = ordered[i];
            var dt = (b.RecordedAtUtc - a.RecordedAtUtc).TotalSeconds;
            if (dt <= 0 || dt > opt.MaxGapSeconds)
            {
                if (lowSpeedRunStart != null)
                    lowSpeedRunStart = null;
                inOverspeed = false;
                continue;
            }

            var segM = StopPeriodDetector.HaversineMeters(a.Latitude, a.Longitude, b.Latitude, b.Longitude);
            distM += segM;

            var vA = SampleSpeedKph(a, b, segM, dt);
            var vB = b.SpeedKph ?? a.SpeedKph;
            var midKph = (int)Math.Clamp(Math.Round((vA + (vB ?? vA)) / 2), 0, 300);
            if (midKph > 10)
                drivingSec += (int)Math.Clamp(dt, 1, opt.MaxGapSeconds);

            var v0ms = KphToMetersPerSec(vA);
            var v1ms = KphToMetersPerSec(vB ?? vA);
            var accel = (v1ms - v0ms) / dt;

            if (accel <= opt.HarshBrakingThresholdMetersPerSec2
                && (b.RecordedAtUtc - lastBrake).TotalSeconds >= opt.EventCooldownSeconds)
            {
                harshBr++;
                lastBrake = b.RecordedAtUtc;
                TryEmit(DriverBehaviorAlertType.HarshBraking, b.RecordedAtUtc, b.SpeedKph, accel);
            }
            else if (accel >= opt.HarshAccelerationThresholdMetersPerSec2
                     && (b.RecordedAtUtc - lastAccel).TotalSeconds >= opt.EventCooldownSeconds)
            {
                harshAcc++;
                lastAccel = b.RecordedAtUtc;
                TryEmit(DriverBehaviorAlertType.HarshAcceleration, b.RecordedAtUtc, b.SpeedKph, accel);
            }

            var sp = b.SpeedKph ?? vB ?? (int)Math.Clamp(Math.Round(vA), 0, 300);
            var over = sp > opt.OverspeedLimitKph;
            if (over && !inOverspeed)
            {
                overspeed++;
                inOverspeed = true;
                TryEmit(DriverBehaviorAlertType.Overspeeding, b.RecordedAtUtc, sp, null);
            }
            else if (!over)
                inOverspeed = false;

            var idleKph = b.SpeedKph ?? a.SpeedKph ?? midKph;
            if (idleKph <= opt.IdleSpeedKph)
            {
                lowSpeedRunStart ??= b.RecordedAtUtc;
            }
            else
            {
                if (lowSpeedRunStart != null)
                {
                    var runSec = (b.RecordedAtUtc - lowSpeedRunStart.Value).TotalSeconds;
                    if (runSec >= opt.ExcessiveIdleGraceSeconds)
                        excessIdleSec += (int)(runSec - opt.ExcessiveIdleGraceSeconds);
                    lowSpeedRunStart = null;
                }
            }
        }

        if (lowSpeedRunStart != null)
        {
            var end = ordered[^1].RecordedAtUtc;
            var runSec = (end - lowSpeedRunStart.Value).TotalSeconds;
            if (runSec >= opt.ExcessiveIdleGraceSeconds)
                excessIdleSec += (int)(runSec - opt.ExcessiveIdleGraceSeconds);
        }

        if (excessIdleSec > 0)
            TryEmit(DriverBehaviorAlertType.ExcessiveIdle, ordered[^1].RecordedAtUtc, 0, excessIdleSec);

        for (var i = 1; i < ordered.Count - 1; i++)
        {
            var p0 = ordered[i - 1];
            var p1 = ordered[i];
            var p2 = ordered[i + 1];
            var dt = (p2.RecordedAtUtc - p0.RecordedAtUtc).TotalSeconds;
            if (dt <= 0 || dt > opt.MaxGapSeconds * 2)
                continue;

            var h0 = InitialBearingDegrees(p0.Latitude, p0.Longitude, p1.Latitude, p1.Longitude, p0.HeadingDegrees);
            var h1 = InitialBearingDegrees(p1.Latitude, p1.Longitude, p2.Latitude, p2.Longitude, p1.HeadingDegrees);
            var dH = Math.Abs(NormalizeHeadingDelta(h1 - h0));
            var yaw = dH / dt;

            var kph = p1.SpeedKph ?? (int)Math.Round((KphFromPoint(p0, p1) + KphFromPoint(p1, p2)) / 2);
            if (kph >= opt.CorneringMinSpeedKph && yaw >= opt.SharpCorneringYawDegPerSec
                && (p1.RecordedAtUtc - lastSharp).TotalSeconds >= opt.EventCooldownSeconds)
            {
                sharp++;
                lastSharp = p1.RecordedAtUtc;
                TryEmit(DriverBehaviorAlertType.SharpCornering, p1.RecordedAtUtc, kph, yaw);
            }
        }

        return new SessionMetrics(
            overspeed,
            harshBr,
            harshAcc,
            sharp,
            excessIdleSec,
            distM / 1000.0,
            drivingSec,
            ordered.Count,
            alerts);
    }

    private static double SampleSpeedKph(GpsPoint a, GpsPoint b, double segMeters, double dt)
    {
        if (a.SpeedKph is int sa && b.SpeedKph is int sb)
            return (sa + sb) / 2.0;
        if (b.SpeedKph is int sb2)
            return sb2;
        if (a.SpeedKph is int sa2)
            return sa2;
        if (dt > 0.3)
            return segMeters / dt * 3.6;
        return 0;
    }

    private static double KphFromPoint(GpsPoint a, GpsPoint b)
    {
        var m = StopPeriodDetector.HaversineMeters(a.Latitude, a.Longitude, b.Latitude, b.Longitude);
        var dt = (b.RecordedAtUtc - a.RecordedAtUtc).TotalSeconds;
        if (dt <= 0.1)
            return 0;
        return m / dt * 3.6;
    }

    private static double KphToMetersPerSec(double kph) => kph / 3.6;

    private static double InitialBearingDegrees(
        double lat1,
        double lon1,
        double lat2,
        double lon2,
        double? hintHeading)
    {
        if (hintHeading is double h && h >= 0 && h <= 360)
            return h;
        var φ1 = lat1 * (Math.PI / 180);
        var φ2 = lat2 * (Math.PI / 180);
        var Δλ = (lon2 - lon1) * (Math.PI / 180);
        var y = Math.Sin(Δλ) * Math.Cos(φ2);
        var x = Math.Cos(φ1) * Math.Sin(φ2) - Math.Sin(φ1) * Math.Cos(φ2) * Math.Cos(Δλ);
        var θ = Math.Atan2(y, x);
        var deg = (θ * 180 / Math.PI + 360) % 360;
        return deg;
    }

    private static double NormalizeHeadingDelta(double delta)
    {
        var d = (delta + 540) % 360 - 180;
        return d;
    }
}
