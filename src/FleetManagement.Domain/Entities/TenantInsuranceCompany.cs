namespace FleetManagement.Domain.Entities;

/// <summary>Tenant-defined insurance company directory.</summary>
public class TenantInsuranceCompany
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
