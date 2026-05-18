using FleetManagement.Domain.Enums;

namespace FleetManagement.Domain.Entities;

/// <summary>Notable driving event for alerts and coaching (throttled during ingestion).</summary>
public class DriverBehaviorAlert
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid DriverId { get; set; }
    public Guid VehicleId { get; set; }

    public DriverBehaviorAlertType AlertType { get; set; }
    public DateTime OccurredAtUtc { get; set; }

    public int? SpeedKph { get; set; }

    /// <summary>Context metric (e.g. longitudinal m/s² or yaw °/s).</summary>
    public double? MetricValue { get; set; }

    public DateTime? AcknowledgedAtUtc { get; set; }

    /// <summary>User who acknowledged (tenant user id).</summary>
    public Guid? AcknowledgedByUserId { get; set; }
}
