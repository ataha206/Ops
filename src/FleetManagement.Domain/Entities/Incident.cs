using FleetManagement.Domain.Enums;

namespace FleetManagement.Domain.Entities;

public class Incident
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid? VehicleId { get; set; }
    public Guid? DriverId { get; set; }
    public Guid? PersonId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public IncidentSeverity Severity { get; set; } = IncidentSeverity.Medium;
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
