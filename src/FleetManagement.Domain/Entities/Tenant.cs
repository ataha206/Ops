using FleetManagement.Domain.Enums;

namespace FleetManagement.Domain.Entities;

public class Tenant
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public SubscriptionPlan SubscriptionPlan { get; set; } = SubscriptionPlan.Basic;
    public string? ContactEmail { get; set; }
    public string? SettingsJson { get; set; }

    /// <summary>ISO 4217 (e.g. ILS, USD, JOD).</summary>
    public string CurrencyCode { get; set; } = "ILS";

    /// <summary>Optional display symbol (e.g. ₪). If empty, clients may derive from <see cref="CurrencyCode"/>.</summary>
    public string? CurrencySymbol { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
