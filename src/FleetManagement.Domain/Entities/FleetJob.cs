using FleetManagement.Domain.Enums;

namespace FleetManagement.Domain.Entities;

public class FleetJob
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public Guid? VehicleId { get; set; }
    public Guid? DriverId { get; set; }
    /// <summary>Assigned field-app user (mobile). Independent of <see cref="DriverId"/>.</summary>
    public Guid? PersonId { get; set; }
    public FleetJobStatus Status { get; set; } = FleetJobStatus.Pending;
    public DateTime? ScheduledAtUtc { get; set; }
    public DateTime? DeadlineAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
