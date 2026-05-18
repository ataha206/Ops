namespace FleetManagement.Api.Telemetry;

/// <summary>Builds trips from GPS samples using stop detection to split movement vs stationary.</summary>
public static class TripDetectionEngine
{
    public sealed record TripDraft(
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

    /// <param name="idleInsideTripMinStop">Minimum duration for idle chunks counted inside a trip (e.g. 1 min).</param>
    public static List<TripDraft> DetectTrips(
        IReadOnlyList<StopPeriodDetector.GpsSample> orderedPoints,
        int stopMaxSpeedKph,
        double stopRadiusMeters,
        TimeSpan minStopDuration,
        TimeSpan idleInsideTripMinStop,
        double minTripDistanceKm,
        int minTripDurationSeconds,
        int tripIdleMaxSpeedKph,
        double tripIdleRadiusMeters)
    {
        var trips = new List<TripDraft>();
        if (orderedPoints.Count < 2)
            return trips;

        var vehicleId = orderedPoints[0].EntityId;
        var plate = orderedPoints[0].DisplayName;

        var stops = StopPeriodDetector.DetectStops(orderedPoints, stopMaxSpeedKph, stopRadiusMeters, minStopDuration);
        stops.Sort((a, b) => a.StartedAtUtc.CompareTo(b.StartedAtUtc));

        var t0 = orderedPoints[0].RecordedAtUtc;
        var t1 = orderedPoints[^1].RecordedAtUtc;

        var windows = new List<(DateTime Start, DateTime End)>();

        if (stops.Count == 0)
        {
            windows.Add((t0, t1));
        }
        else
        {
            if (stops[0].StartedAtUtc > t0)
                windows.Add((t0, stops[0].StartedAtUtc));

            for (var i = 0; i < stops.Count - 1; i++)
                windows.Add((stops[i].EndedAtUtc, stops[i + 1].StartedAtUtc));

            if (stops[^1].EndedAtUtc < t1)
                windows.Add((stops[^1].EndedAtUtc, t1));
        }

        foreach (var (wStart, wEnd) in windows)
        {
            var span = wEnd - wStart;
            if (span <= TimeSpan.Zero)
                continue;

            var pts = orderedPoints.Where(p => p.RecordedAtUtc >= wStart && p.RecordedAtUtc <= wEnd).ToList();
            if (pts.Count < 2)
                continue;

            var distanceKm = PolylineLengthKm(pts);
            var durationSec = (int)Math.Clamp((pts[^1].RecordedAtUtc - pts[0].RecordedAtUtc).TotalSeconds, 0, int.MaxValue);
            if (distanceKm < minTripDistanceKm || durationSec < minTripDurationSeconds)
                continue;

            var idleSec = SumIdleInsideTrip(pts, tripIdleMaxSpeedKph, tripIdleRadiusMeters, idleInsideTripMinStop);
            var maxSpeed = pts.Max(p => p.SpeedKph);

            trips.Add(new TripDraft(
                vehicleId,
                plate,
                pts[0].RecordedAtUtc,
                pts[^1].RecordedAtUtc,
                pts[0].Latitude,
                pts[0].Longitude,
                pts[^1].Latitude,
                pts[^1].Longitude,
                Math.Round(distanceKm, 3),
                durationSec,
                idleSec,
                maxSpeed,
                pts.Count));
        }

        return trips;
    }

    private static double PolylineLengthKm(List<StopPeriodDetector.GpsSample> pts)
    {
        double m = 0;
        for (var i = 1; i < pts.Count; i++)
        {
            m += StopPeriodDetector.HaversineMeters(
                pts[i - 1].Latitude,
                pts[i - 1].Longitude,
                pts[i].Latitude,
                pts[i].Longitude);
        }

        return m / 1000.0;
    }

    private static int SumIdleInsideTrip(
        List<StopPeriodDetector.GpsSample> tripPoints,
        int maxSpeedKph,
        double radiusMeters,
        TimeSpan minStopDuration)
    {
        if (tripPoints.Count < 2)
            return 0;
        var inner = StopPeriodDetector.DetectStops(tripPoints, maxSpeedKph, radiusMeters, minStopDuration);
        return inner.Sum(s => s.DurationSeconds);
    }
}
