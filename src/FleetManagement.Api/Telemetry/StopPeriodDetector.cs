namespace FleetManagement.Api.Telemetry;

/// <summary>
/// Detects stationary periods from time-ordered GPS samples (speed + radius from stop anchor).
/// </summary>
public static class StopPeriodDetector
{
    public sealed record GpsSample(
        Guid EntityId,
        string DisplayName,
        double Latitude,
        double Longitude,
        DateTime RecordedAtUtc,
        int? SpeedKph);

    public sealed record StopSegment(
        Guid EntityId,
        string DisplayName,
        DateTime StartedAtUtc,
        DateTime EndedAtUtc,
        double Latitude,
        double Longitude,
        int DurationSeconds,
        double MaxRadiusMeters);

    public static List<StopSegment> DetectStops(
        IReadOnlyList<GpsSample> orderedPoints,
        int maxSpeedKph,
        double radiusMeters,
        TimeSpan minDuration)
    {
        var stops = new List<StopSegment>();
        if (orderedPoints.Count == 0)
            return stops;

        GpsSample? anchor = null;
        GpsSample? segStart = null;
        GpsSample? segEnd = null;
        double maxR = 0;
        var sumLat = 0d;
        var sumLon = 0d;
        var nPts = 0;

        void FlushStop()
        {
            if (anchor == null || segStart == null || segEnd == null || nPts == 0)
                return;
            var span = segEnd.RecordedAtUtc - segStart.RecordedAtUtc;
            if (span >= minDuration)
            {
                var dur = (int)Math.Clamp(span.TotalSeconds, 0, int.MaxValue);
                stops.Add(new StopSegment(
                    segStart.EntityId,
                    segStart.DisplayName,
                    segStart.RecordedAtUtc,
                    segEnd.RecordedAtUtc,
                    sumLat / nPts,
                    sumLon / nPts,
                    dur,
                    maxR));
            }

            anchor = null;
            segStart = null;
            segEnd = null;
            maxR = 0;
            sumLat = 0;
            sumLon = 0;
            nPts = 0;
        }

        foreach (var p in orderedPoints)
        {
            var lowSpeed = p.SpeedKph == null || p.SpeedKph <= maxSpeedKph;

            if (anchor == null)
            {
                if (lowSpeed)
                {
                    anchor = p;
                    segStart = p;
                    segEnd = p;
                    maxR = 0;
                    sumLat = p.Latitude;
                    sumLon = p.Longitude;
                    nPts = 1;
                }
                continue;
            }

            var d = HaversineMeters(anchor.Latitude, anchor.Longitude, p.Latitude, p.Longitude);

            if (lowSpeed && d <= radiusMeters)
            {
                segEnd = p;
                maxR = Math.Max(maxR, d);
                sumLat += p.Latitude;
                sumLon += p.Longitude;
                nPts++;
                continue;
            }

            FlushStop();

            if (lowSpeed)
            {
                anchor = p;
                segStart = p;
                segEnd = p;
                maxR = 0;
                sumLat = p.Latitude;
                sumLon = p.Longitude;
                nPts = 1;
            }
            else
            {
                anchor = null;
            }
        }

        FlushStop();

        return stops;
    }

    public static double HaversineMeters(double lat1, double lon1, double lat2, double lon2)
    {
        const double r = 6371000.0;
        var φ1 = lat1 * (Math.PI / 180);
        var φ2 = lat2 * (Math.PI / 180);
        var Δφ = (lat2 - lat1) * (Math.PI / 180);
        var Δλ = (lon2 - lon1) * (Math.PI / 180);
        var a = Math.Sin(Δφ / 2) * Math.Sin(Δφ / 2)
                + Math.Cos(φ1) * Math.Cos(φ2) * Math.Sin(Δλ / 2) * Math.Sin(Δλ / 2);
        return 2 * r * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }
}
