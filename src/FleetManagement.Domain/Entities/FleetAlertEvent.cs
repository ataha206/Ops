using FleetManagement.Domain.Enums;

namespace FleetManagement.Domain.Entities;

/// <summary>Audit trail for a fired fleet alert (channels actually invoked are logged).</summary>
public sealed class FleetAlertEvent
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid RuleId { get; set; }
    public Guid VehicleId { get; set; }
    public FleetAlertRuleType RuleType { get; set; }
    public DateTime FiredAtUtc { get; set; }
    public string Title { get; set; } = "";
    public string? Detail { get; set; }
    public FleetAlertChannels ChannelsDispatched { get; set; }
    /// <summary>Per-channel status text or JSON.</summary>
    public string? DispatchLog { get; set; }
}
