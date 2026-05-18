namespace FleetManagement.Api.Alerts;

/// <summary>Optional filter for geofence enter/exit rules.</summary>
public sealed class GeofenceRuleParameters
{
    public Guid? GeofenceId { get; set; }
}

public sealed class SpeedRuleParameters
{
    public int MaxKph { get; set; } = 100;
}

public sealed class IdleRuleParameters
{
    public int IdleMinutes { get; set; } = 30;
}

public sealed class BatteryRuleParameters
{
    public int MinPercent { get; set; } = 15;
}

/// <summary>No telemetry / no fix thresholds for scheduled checks.</summary>
public sealed class StaleRuleParameters
{
    public int MinutesWithoutFix { get; set; } = 20;
}

/// <summary>
/// Work window in UTC (same calendar day segment). <see cref="WorkDays"/> uses .NET <see cref="DayOfWeek"/> integers.
/// </summary>
public sealed class BusinessHoursRuleParameters
{
    public string WorkStart { get; set; } = "06:00";

    public string WorkEnd { get; set; } = "22:00";

    /// <summary>Default Monday–Friday when null or empty.</summary>
    public int[]? WorkDays { get; set; }
}
