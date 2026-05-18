using FleetManagement.Domain.Enums;

namespace FleetManagement.Domain.Entities;

/// <summary>
/// A human using the mobile field app (tasks, PTT, etc.). Not the same entity as <see cref="Driver"/>,
/// which is tied to fleet vehicles and telematics context.
/// </summary>
public class Person
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public PersonKind Kind { get; set; } = PersonKind.FieldWorker;
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    // —— Field app / mobile GPS (mirrors vehicle live fields; no Teltonika) ——
    public double? LastLatitude { get; set; }
    public double? LastLongitude { get; set; }
    public DateTime? LastGpsAtUtc { get; set; }
    public VehicleLiveState LiveState { get; set; } = VehicleLiveState.Offline;
    public int? LastSpeedKph { get; set; }
    public double? LastHeadingDegrees { get; set; }
    public Guid? InsideGeofenceId { get; set; }
    public DateTime? IdleSinceUtc { get; set; }
    public int? LastBatteryPercent { get; set; }
}
