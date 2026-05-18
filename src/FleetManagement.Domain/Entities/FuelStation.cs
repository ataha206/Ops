namespace FleetManagement.Domain.Entities;

/// <summary>Tenant directory of fuel stations / vendors (for reporting and log linking).</summary>
public class FuelStation
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string Name { get; set; } = "";
    public string? Address { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
