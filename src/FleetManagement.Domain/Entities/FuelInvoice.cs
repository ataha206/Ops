namespace FleetManagement.Domain.Entities;

/// <summary>Optional batch invoice header linking multiple fuel purchases (supplier / card statement).</summary>
public class FuelInvoice
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string InvoiceNumber { get; set; } = "";
    public string? SupplierName { get; set; }
    public DateTime IssuedAtUtc { get; set; } = DateTime.UtcNow;
    public decimal TotalAmount { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
