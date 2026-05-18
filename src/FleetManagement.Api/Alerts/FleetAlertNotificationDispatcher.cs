using FleetManagement.Domain.Entities;
using FleetManagement.Domain.Enums;

namespace FleetManagement.Api.Alerts;

/// <summary>Routes alert dispatches to configured channels (integrations can replace stubs).</summary>
public sealed class FleetAlertNotificationDispatcher
{
    private readonly ILogger<FleetAlertNotificationDispatcher> _logger;

    public FleetAlertNotificationDispatcher(ILogger<FleetAlertNotificationDispatcher> logger) => _logger = logger;

    public Task DispatchAsync(FleetAlertRule rule, FleetAlertEvent evt, Vehicle vehicle, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var parts = new List<string>();

        if (rule.Channels.HasFlag(FleetAlertChannels.Log))
        {
            _logger.LogWarning(
                "Fleet alert [{Rule}] {Title} — vehicle {Plate} ({VehicleId}): {Detail}",
                rule.Name, evt.Title, vehicle.PlateNumber, vehicle.Id, evt.Detail);
            parts.Add("log:sent");
        }

        if (rule.Channels.HasFlag(FleetAlertChannels.Email))
        {
            _logger.LogInformation(
                "Fleet alert email (stub): rule={Rule}, recipients={Recipients}, title={Title}",
                rule.Name, rule.RecipientEmails ?? "(none)", evt.Title);
            parts.Add("email:stub");
        }

        if (rule.Channels.HasFlag(FleetAlertChannels.Sms))
        {
            _logger.LogInformation(
                "Fleet alert SMS (stub): rule={Rule}, recipients={Recipients}, title={Title}",
                rule.Name, rule.RecipientPhones ?? "(none)", evt.Title);
            parts.Add("sms:stub");
        }

        if (rule.Channels.HasFlag(FleetAlertChannels.Push))
        {
            _logger.LogInformation("Fleet alert push (stub): rule={Rule}, title={Title}", rule.Name, evt.Title);
            parts.Add("push:stub");
        }

        if (rule.Channels.HasFlag(FleetAlertChannels.WhatsApp))
        {
            _logger.LogInformation(
                "Fleet alert WhatsApp (stub): rule={Rule}, phones={Phones}, title={Title}",
                rule.Name, rule.RecipientPhones ?? "(none)", evt.Title);
            parts.Add("whatsapp:stub");
        }

        evt.DispatchLog = parts.Count == 0 ? null : string.Join("; ", parts);
        evt.ChannelsDispatched = rule.Channels;
        return Task.CompletedTask;
    }
}
