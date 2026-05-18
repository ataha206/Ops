namespace FleetManagement.Domain.Entities;

/// <summary>Aggregated behavior metrics and score for one driver on one UTC calendar day.</summary>
public class DriverBehaviorDailySummary
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid DriverId { get; set; }

    /// <summary>UTC date (time component ignored).</summary>
    public DateTime SummaryDateUtc { get; set; }

    /// <summary>0–100 safety score for that day.</summary>
    public int Score { get; set; }

    public int OverspeedCount { get; set; }
    public int HarshBrakingCount { get; set; }
    public int HarshAccelerationCount { get; set; }
    public int SharpCorneringCount { get; set; }

    /// <summary>Seconds of idling beyond configured grace (low speed / stationary).</summary>
    public int ExcessiveIdleSeconds { get; set; }

    public double DistanceKm { get; set; }
    public int DrivingTimeSeconds { get; set; }
    public int GpsSampleCount { get; set; }

    public DateTime ComputedAtUtc { get; set; } = DateTime.UtcNow;
}
