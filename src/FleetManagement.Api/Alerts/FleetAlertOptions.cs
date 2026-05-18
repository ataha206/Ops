namespace FleetManagement.Api.Alerts;

public sealed class FleetAlertOptions
{
    public const string SectionName = "FleetAlerts";

    public bool Enabled { get; set; } = true;

    /// <summary>Background pass for GPS loss, long idle, and similar rules.</summary>
    public int MonitorIntervalMinutes { get; set; } = 5;
}
