namespace FleetManagement.Domain.Enums;

[Flags]
public enum FleetAlertChannels
{
    None = 0,
    Log = 1,
    Email = 2,
    Sms = 4,
    Push = 8,
    WhatsApp = 16
}
