namespace FleetManagement.Api.Telemetry;

/// <summary>Configuration for trip detection and optional scheduled reconstruction.</summary>
public sealed class TripEngineOptions
{
    public const string SectionName = "TripEngine";

    /// <summary>When false, <see cref="TripReconstructionHostedService"/> does not run.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>How often to rebuild recent trips for all tenants (minutes).</summary>
    public int IntervalMinutes { get; set; } = 60;

    /// <summary>Time window to recompute on each scheduled run (days).</summary>
    public int LookbackDays { get; set; } = 7;

    public int StopMaxSpeedKph { get; set; } = 5;

    public double StopRadiusMeters { get; set; } = 50;

    /// <summary>Minimum duration to treat as a "stop" between trips.</summary>
    public int MinStopDurationMinutes { get; set; } = 3;

    /// <summary>Shorter idle segments inside a trip count toward idle seconds on each trip row.</summary>
    public int IdleInsideTripMinStopMinutes { get; set; } = 1;

    public double MinTripDistanceKm { get; set; } = 0.1;

    public int MinTripDurationSeconds { get; set; } = 60;

    public int TripIdleMaxSpeedKph { get; set; } = 5;

    public double TripIdleRadiusMeters { get; set; } = 50;
}
