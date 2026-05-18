namespace FleetManagement.Domain.Enums;

public enum FleetAlertRuleType
{
    GeofenceEnter = 0,
    GeofenceExit = 1,
    Overspeed = 2,
    LongStop = 3,
    DeviceDisconnect = 4,
    GpsLost = 5,
    LowBattery = 6,
    OutsideBusinessHours = 7
}
