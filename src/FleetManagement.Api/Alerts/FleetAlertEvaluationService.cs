using System.Text.Json;
using FleetManagement.Api.Geofencing;
using FleetManagement.Api.Telematics;
using FleetManagement.Domain.Entities;
using FleetManagement.Domain.Enums;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Alerts;

public sealed class FleetAlertEvaluationService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly FleetAlertNotificationDispatcher _dispatcher;

    public FleetAlertEvaluationService(FleetAlertNotificationDispatcher dispatcher) => _dispatcher = dispatcher;

    public async Task EvaluateAfterGpsAsync(
        FleetDbContext db,
        Vehicle vehicle,
        TeltonikaGpsRecord latest,
        Guid? previousInsideGeofenceId,
        CancellationToken ct)
    {
        var rules = await db.FleetAlertRules.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(r => r.TenantId == vehicle.TenantId && r.IsEnabled)
            .ToListAsync(ct);

        var geofences = await db.Geofences.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(g => g.TenantId == vehicle.TenantId && g.IsActive)
            .OrderBy(g => g.Name)
            .ToListAsync(ct);

        var ringList = new List<(Guid Id, List<GeofencePolygon.LatLng> Ring)>();
        foreach (var g in geofences)
        {
            if (GeofencePolygon.TryParseRing(g.PolygonJson, out var ring, out _))
                ringList.Add((g.Id, ring));
        }

        var newInside =
            GeofencePolygon.FirstContainingFence(latest.Latitude, latest.Longitude, ringList);

        var firedAt = latest.RecordedAtUtc;
        var speed = latest.SpeedKph ?? 0;

        foreach (var rule in rules)
        {
            if (!RuleAppliesToVehicle(rule, vehicle.Id))
                continue;

            switch (rule.RuleType)
            {
                case FleetAlertRuleType.DeviceDisconnect:
                case FleetAlertRuleType.GpsLost:
                    continue;

                case FleetAlertRuleType.GeofenceEnter:
                    if (ShouldFireGeofenceEnter(rule, previousInsideGeofenceId, newInside))
                    {
                        await TryFireAsync(db, rule, vehicle, FleetAlertRuleType.GeofenceEnter, "Geofence enter",
                            GeofenceMessage("Entered", newInside, geofences), firedAt, ct);
                    }
                    break;

                case FleetAlertRuleType.GeofenceExit:
                    if (ShouldFireGeofenceExit(rule, previousInsideGeofenceId, newInside))
                    {
                        await TryFireAsync(db, rule, vehicle, FleetAlertRuleType.GeofenceExit, "Geofence exit",
                            GeofenceMessage("Left", previousInsideGeofenceId, geofences), firedAt, ct);
                    }
                    break;

                case FleetAlertRuleType.Overspeed:
                    if (TryDeserialize(rule.ParametersJson, out SpeedRuleParameters? sp) && sp != null
                        && latest.SpeedKph is > 0 and var sk && sk > sp.MaxKph)
                    {
                        await TryFireAsync(db, rule, vehicle, FleetAlertRuleType.Overspeed, "Overspeed",
                            $"{sk} kph (limit {sp.MaxKph})", firedAt, ct);
                    }
                    break;

                case FleetAlertRuleType.LongStop:
                    if (TryDeserialize(rule.ParametersJson, out IdleRuleParameters? ip) && ip != null
                        && vehicle.IdleSinceUtc != null)
                    {
                        var mins = (latest.RecordedAtUtc - vehicle.IdleSinceUtc.Value).TotalMinutes;
                        if (mins >= ip.IdleMinutes)
                        {
                            await TryFireAsync(db, rule, vehicle, FleetAlertRuleType.LongStop, "Long stop",
                                $"Stopped ~{mins:0} min (threshold {ip.IdleMinutes})", firedAt, ct);
                        }
                    }
                    break;

                case FleetAlertRuleType.LowBattery when TryDeserialize(rule.ParametersJson, out BatteryRuleParameters? bp)
                                                     && bp != null:
                {
                    var bat = latest.BatteryPercent ?? vehicle.LastBatteryPercent;
                    if (bat is int b && b <= bp.MinPercent)
                    {
                        await TryFireAsync(db, rule, vehicle, FleetAlertRuleType.LowBattery, "Low battery",
                            $"{b}% (threshold {bp.MinPercent}%)", firedAt, ct);
                    }
                    break;
                }

                case FleetAlertRuleType.OutsideBusinessHours
                    when speed > 0 && TryDeserialize(rule.ParametersJson, out BusinessHoursRuleParameters? bh)
                                    && bh != null && BusinessHoursEvaluator.IsOutside(firedAt, bh):
                    await TryFireAsync(db, rule, vehicle, FleetAlertRuleType.OutsideBusinessHours,
                        "Movement outside business hours", null, firedAt, ct);
                    break;
            }
        }
    }

    /// <summary>Runs stale / idle checks that do not need a fresh GPS batch.</summary>
    public async Task EvaluateMonitorPassAsync(FleetDbContext db, CancellationToken ct)
    {
        var utcNow = DateTime.UtcNow;
        var vehicles = await db.Vehicles.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(v => v.TelematicsImei != null)
            .ToListAsync(ct);
        if (vehicles.Count == 0)
            return;

        var tenantIds = vehicles.Select(v => v.TenantId).Distinct().ToList();
        var rules = await db.FleetAlertRules.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(r => tenantIds.Contains(r.TenantId) && r.IsEnabled)
            .ToListAsync(ct);
        var rulesByTenant = rules
            .GroupBy(r => r.TenantId)
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var vehicle in vehicles)
        {
            if (!rulesByTenant.TryGetValue(vehicle.TenantId, out var list))
                continue;

            foreach (var rule in list)
            {
                if (!RuleAppliesToVehicle(rule, vehicle.Id))
                    continue;

                switch (rule.RuleType)
                {
                    case FleetAlertRuleType.DeviceDisconnect:
                    case FleetAlertRuleType.GpsLost:
                        if (!TryDeserialize(rule.ParametersJson, out StaleRuleParameters? sp) || sp == null)
                            break;
                        var staleFor = vehicle.LastGpsAtUtc == null
                            ? TimeSpan.MaxValue
                            : utcNow - vehicle.LastGpsAtUtc.Value;
                        if (staleFor < TimeSpan.FromMinutes(Math.Max(1, sp.MinutesWithoutFix)))
                            break;
                        var title = rule.RuleType == FleetAlertRuleType.GpsLost ? "GPS loss" : "Device offline";
                        await TryFireAsync(db, rule, vehicle, rule.RuleType, title,
                            $"Last GPS: {vehicle.LastGpsAtUtc:u}", utcNow, ct);
                        break;

                    case FleetAlertRuleType.LongStop when TryDeserialize(rule.ParametersJson, out IdleRuleParameters? ip)
                                                          && ip != null
                                                          && vehicle.IdleSinceUtc != null:
                    {
                        var mins = (utcNow - vehicle.IdleSinceUtc.Value).TotalMinutes;
                        if (mins >= ip.IdleMinutes)
                        {
                            await TryFireAsync(db, rule, vehicle, FleetAlertRuleType.LongStop, "Long stop",
                                $"Stopped ~{mins:0} min (threshold {ip.IdleMinutes})", utcNow, ct);
                        }
                        break;
                    }

                    case FleetAlertRuleType.OutsideBusinessHours:
                        if ((vehicle.LastSpeedKph ?? 0) <= 0 || vehicle.LastGpsAtUtc == null)
                            break;
                        if ((utcNow - vehicle.LastGpsAtUtc.Value) >= TimeSpan.FromMinutes(30))
                            break;
                        if (!TryDeserialize(rule.ParametersJson, out BusinessHoursRuleParameters? bh) || bh == null)
                            break;
                        if (!BusinessHoursEvaluator.IsOutside(utcNow, bh))
                            break;
                        await TryFireAsync(db, rule, vehicle, FleetAlertRuleType.OutsideBusinessHours,
                            "Movement outside business hours", null, utcNow, ct);
                        break;
                }
            }
        }
    }

    private static bool ShouldFireGeofenceEnter(FleetAlertRule rule, Guid? prev, Guid? neu)
    {
        if (neu == null || neu == prev)
            return false;
        if (!TryDeserialize(rule.ParametersJson, out GeofenceRuleParameters? p) || p == null)
            return false;
        if (p.GeofenceId is Guid g)
            return neu == g;
        return true;
    }

    private static bool ShouldFireGeofenceExit(FleetAlertRule rule, Guid? prev, Guid? neu)
    {
        if (prev == null || prev == neu)
            return false;
        if (!TryDeserialize(rule.ParametersJson, out GeofenceRuleParameters? p) || p == null)
            return false;
        if (p.GeofenceId is Guid g)
            return prev == g;
        return true;
    }

    private static string? GeofenceMessage(string verb, Guid? fenceId, List<Geofence> geofences)
    {
        if (fenceId == null)
            return $"{verb} geofence.";
        var name = geofences.FirstOrDefault(g => g.Id == fenceId)?.Name;
        return name == null ? $"{verb} zone {fenceId}" : $"{verb} {name}";
    }

    private static bool RuleAppliesToVehicle(FleetAlertRule rule, Guid vehicleId)
    {
        if (string.IsNullOrWhiteSpace(rule.VehicleIdsJson))
            return true;
        try
        {
            var ids = JsonSerializer.Deserialize<List<Guid>>(rule.VehicleIdsJson, SerializerOptions);
            return ids is { Count: > 0 } && ids.Contains(vehicleId);
        }
        catch
        {
            return false;
        }
    }

    private async Task TryFireAsync(
        FleetDbContext db,
        FleetAlertRule rule,
        Vehicle vehicle,
        FleetAlertRuleType type,
        string title,
        string? detail,
        DateTime firedAt,
        CancellationToken ct)
    {
        var cooldown = TimeSpan.FromMinutes(Math.Max(1, rule.CooldownMinutes));
        var lastAt = await db.FleetAlertEvents.IgnoreQueryFilters()
            .Where(e => e.RuleId == rule.Id && e.VehicleId == vehicle.Id)
            .OrderByDescending(e => e.FiredAtUtc)
            .Select(e => (DateTime?)e.FiredAtUtc)
            .FirstOrDefaultAsync(ct);

        if (lastAt.HasValue && firedAt - lastAt.Value < cooldown)
            return;

        var evt = new FleetAlertEvent
        {
            Id = Guid.NewGuid(),
            TenantId = vehicle.TenantId,
            RuleId = rule.Id,
            VehicleId = vehicle.Id,
            RuleType = type,
            FiredAtUtc = firedAt,
            Title = title,
            Detail = detail,
            ChannelsDispatched = FleetAlertChannels.None
        };

        db.FleetAlertEvents.Add(evt);
        await _dispatcher.DispatchAsync(rule, evt, vehicle, ct);
    }

    private static bool TryDeserialize<T>(string json, out T? value) where T : class
    {
        value = null;
        try
        {
            value = JsonSerializer.Deserialize<T>(json, SerializerOptions);
            return value != null;
        }
        catch
        {
            return false;
        }
    }
}
