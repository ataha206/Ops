using FleetManagement.Api.Services;
using Microsoft.Extensions.Options;

namespace FleetManagement.Api.Telemetry;

/// <summary>Periodically recomputes trips from GPS for all active tenants (background; uses scoped DB).</summary>
public sealed class TripReconstructionHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TripEngineOptions _options;
    private readonly ILogger<TripReconstructionHostedService> _logger;

    public TripReconstructionHostedService(
        IServiceScopeFactory scopeFactory,
        IOptions<TripEngineOptions> options,
        ILogger<TripReconstructionHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Trip reconstruction is disabled (TripEngine:Enabled=false).");
            return;
        }

        var interval = TimeSpan.FromMinutes(Math.Max(5, _options.IntervalMinutes));
        _logger.LogInformation(
            "Trip reconstruction scheduled every {Minutes} minutes (lookback {Days} days).",
            interval.TotalMinutes,
            _options.LookbackDays);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var trips = scope.ServiceProvider.GetRequiredService<TripProcessingService>();
                await trips.RebuildRecentForAllTenantsAsync(_options.LookbackDays, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Trip reconstruction pass failed.");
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
