using FleetManagement.Api.Services;
using Microsoft.Extensions.Options;

namespace FleetManagement.Api.Telemetry;

public sealed class DriverBehaviorHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly DriverBehaviorOptions _options;
    private readonly ILogger<DriverBehaviorHostedService> _logger;

    public DriverBehaviorHostedService(
        IServiceScopeFactory scopeFactory,
        IOptions<DriverBehaviorOptions> options,
        ILogger<DriverBehaviorHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Driver behavior rebuild is disabled (DriverBehavior:Enabled=false).");
            return;
        }

        var interval = TimeSpan.FromMinutes(Math.Max(15, _options.IntervalMinutes));
        _logger.LogInformation(
            "Driver behavior scoring scheduled every {Minutes} minutes (lookback {Days} days).",
            interval.TotalMinutes,
            _options.LookbackDays);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var svc = scope.ServiceProvider.GetRequiredService<DriverBehaviorProcessingService>();
                await svc.RebuildRecentForAllTenantsAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Driver behavior rebuild pass failed.");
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
