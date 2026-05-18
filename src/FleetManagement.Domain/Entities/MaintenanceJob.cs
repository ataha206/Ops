using FleetManagement.Domain.Enums;

namespace FleetManagement.Domain.Entities;

public class MaintenanceJob
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid VehicleId { get; set; }
    public string Title { get; set; } = "";
    public MaintenanceType Type { get; set; } = MaintenanceType.Preventive;
    public int? OdometerKm { get; set; }
    public DateTime? ScheduledAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public string? Notes { get; set; }
    public MaintenanceJobStatus Status { get; set; } = MaintenanceJobStatus.Scheduled;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
