namespace FleetManagement.Domain.Entities;

public class FuelLog
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid VehicleId { get; set; }
    public decimal Liters { get; set; }
    public decimal Cost { get; set; }
    public int? OdometerKm { get; set; }
    public DateTime FilledAtUtc { get; set; } = DateTime.UtcNow;
    /// <summary>Free-text name when no <see cref="FuelStationId"/> is set.</summary>
    public string? StationName { get; set; }

    public Guid? FuelStationId { get; set; }
    public Guid? FuelInvoiceId { get; set; }
    public string? Notes { get; set; }
}
