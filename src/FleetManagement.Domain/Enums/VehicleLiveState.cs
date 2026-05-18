namespace FleetManagement.Domain.Enums;

/// <summary>Telemetry-derived fleet presence (separate from operational <see cref="VehicleStatus"/>).</summary>
public enum VehicleLiveState
{
    /// <summary>Moving or recently moving under power.</summary>
    Active = 0,

    /// <summary>Engine on / ignition but not moving (idling).</summary>
    Idle = 1,

    /// <summary>No recent GPS / device offline.</summary>
    Offline = 2,
}
