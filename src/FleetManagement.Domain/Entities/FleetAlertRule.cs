using FleetManagement.Domain.Enums;

namespace FleetManagement.Domain.Entities;

/// <summary>Tenant-defined alert rule (geofence, speed, telemetry SLA, etc.).</summary>
public sealed class FleetAlertRule
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string Name { get; set; } = "";
    public bool IsEnabled { get; set; } = true;
    public FleetAlertRuleType RuleType { get; set; }

    /// <summary>JSON payload; shape depends on <see cref="RuleType"/>.</summary>
    public string ParametersJson { get; set; } = "{}";

    public FleetAlertChannels Channels { get; set; } = FleetAlertChannels.Log;

    /// <summary>Suppress repeat fires for same vehicle shorter than this window.</summary>
    public int CooldownMinutes { get; set; } = 15;

    public string? RecipientEmails { get; set; }

    /// <summary>E.164 or local numbers; comma-separated.</summary>
    public string? RecipientPhones { get; set; }

    /// <summary>JSON array of vehicle GUID strings; null/empty = all vehicles in tenant.</summary>
    public string? VehicleIdsJson { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
