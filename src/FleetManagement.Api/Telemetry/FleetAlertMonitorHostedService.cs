using FleetManagement.Api.Alerts;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.Extensions.Options;

namespace FleetManagement.Api.Telemetry;

/// <summary>Timer-based checks for GPS loss, long idle without a new fix, and business-hour movement.</summary>
public sealed class FleetAlertMonitorHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly FleetAlertOptions _options;
    private readonly ILogger<FleetAlertMonitorHostedService> _logger;

    public FleetAlertMonitorHostedService(
        IServiceScopeFactory scopeFactory,
        IOptions<FleetAlertOptions> options,
        ILogger<FleetAlertMonitorHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Fleet alert monitor is disabled (FleetAlerts:Enabled=false).");
            return;
        }

        var interval = TimeSpan.FromMinutes(Math.Max(1, _options.MonitorIntervalMinutes));
        _logger.LogInformation(
            "Fleet alert monitor started (interval {Minutes} minutes).",
            interval.TotalMinutes);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
                var eval = scope.ServiceProvider.GetRequiredService<FleetAlertEvaluationService>();
                await eval.EvaluateMonitorPassAsync(db, stoppingToken);
                await db.SaveChangesAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Fleet alert monitor pass failed.");
            }

            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
