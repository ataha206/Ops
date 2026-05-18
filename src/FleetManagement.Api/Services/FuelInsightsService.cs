using FleetManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Services;

/// <summary>
/// Consumption segments (odometer deltas) and heuristic fuel anomalies for a date window.
/// </summary>
public sealed class FuelInsightsService
{
    public sealed record FuelEfficiencySegmentDto(
        Guid VehicleId,
        string PlateNumber,
        DateTime PreviousFillUtc,
        DateTime CurrentFillUtc,
        int? PreviousOdometerKm,
        int? CurrentOdometerKm,
        int DeltaKm,
        decimal LitersForSegment,
        decimal? LitersPer100Km);

    public sealed record FuelAnomalyDto(
        string Kind,
        Guid FuelLogId,
        Guid VehicleId,
        string PlateNumber,
        DateTime FilledAtUtc,
        string Detail,
        decimal? MetricValue);

    public sealed record FuelSpendSummaryDto(
        Guid VehicleId,
        string PlateNumber,
        decimal TotalLiters,
        decimal TotalCost,
        int FillCount);

    public sealed record FuelInsightsDto(
        IReadOnlyList<FuelEfficiencySegmentDto> EfficiencySegments,
        IReadOnlyList<FuelAnomalyDto> Anomalies,
        IReadOnlyList<FuelSpendSummaryDto> SpendByVehicle);

    public async Task<FuelInsightsDto> BuildAsync(
        FleetDbContext db,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken ct = default)
    {
        var rows = await (
                from f in db.FuelLogs.AsNoTracking()
                join v in db.Vehicles.AsNoTracking() on f.VehicleId equals v.Id
                where f.FilledAtUtc >= fromUtc && f.FilledAtUtc <= toUtc
                orderby f.VehicleId, f.FilledAtUtc
                select new LogRow(f.Id, f.VehicleId, v.PlateNumber, f.Liters, f.Cost, f.OdometerKm, f.FilledAtUtc))
            .ToListAsync(ct);

        var spend = rows
            .GroupBy(x => (x.VehicleId, x.PlateNumber))
            .Select(g => new FuelSpendSummaryDto(
                g.Key.VehicleId,
                g.Key.PlateNumber,
                g.Sum(x => x.Liters),
                g.Sum(x => x.Cost),
                g.Count()))
            .OrderByDescending(s => s.TotalCost)
            .ToList();

        var segments = new List<FuelEfficiencySegmentDto>();
        var anomalies = new List<FuelAnomalyDto>();

        foreach (var g in rows.GroupBy(x => (x.VehicleId, x.PlateNumber)))
        {
            var ordered = g.OrderBy(x => x.FilledAtUtc).ToList();
            var positiveLiters = ordered.Where(x => x.Liters > 0).Select(x => x.Liters).ToList();
            var medianLit = Median(positiveLiters);

            for (var i = 0; i < ordered.Count; i++)
            {
                var curr = ordered[i];
                if (curr.Liters <= 0)
                {
                    anomalies.Add(new FuelAnomalyDto(
                        "NonPositiveLiters",
                        curr.Id,
                        curr.VehicleId,
                        g.Key.PlateNumber,
                        curr.FilledAtUtc,
                        "Liters is zero or negative.",
                        curr.Liters));
                }

                if (medianLit is { } med && positiveLiters.Count >= 4 && curr.Liters > med * 2.5m)
                {
                    anomalies.Add(new FuelAnomalyDto(
                        "HighFillVolume",
                        curr.Id,
                        curr.VehicleId,
                        g.Key.PlateNumber,
                        curr.FilledAtUtc,
                        $"Fill {curr.Liters:F1} L is high vs typical median {med:F1} L for this vehicle.",
                        curr.Liters));
                }

                if (i > 0)
                {
                    var prev = ordered[i - 1];
                    if (prev.OdometerKm is { } po && curr.OdometerKm is { } co)
                    {
                        if (co < po)
                        {
                            anomalies.Add(new FuelAnomalyDto(
                                "OdometerDecreased",
                                curr.Id,
                                curr.VehicleId,
                                g.Key.PlateNumber,
                                curr.FilledAtUtc,
                                $"Odometer went backwards ({co} km after {po} km).",
                                co));
                        }
                        else if (co > po && curr.Liters > 0)
                        {
                            var dkm = co - po;
                            if (dkm > 0)
                            {
                                var l100 = curr.Liters / dkm * 100m;
                                segments.Add(new FuelEfficiencySegmentDto(
                                    curr.VehicleId,
                                    g.Key.PlateNumber,
                                    prev.FilledAtUtc,
                                    curr.FilledAtUtc,
                                    po,
                                    co,
                                    dkm,
                                    curr.Liters,
                                    l100));

                                if (l100 > 35m)
                                {
                                    anomalies.Add(new FuelAnomalyDto(
                                        "VeryHighConsumption",
                                        curr.Id,
                                        curr.VehicleId,
                                        g.Key.PlateNumber,
                                        curr.FilledAtUtc,
                                        $"{l100:F1} L/100 km — check odometer or tank reading.",
                                        l100));
                                }
                                else if (l100 < 2m && dkm > 50)
                                {
                                    anomalies.Add(new FuelAnomalyDto(
                                        "VeryLowConsumption",
                                        curr.Id,
                                        curr.VehicleId,
                                        g.Key.PlateNumber,
                                        curr.FilledAtUtc,
                                        $"{l100:F1} L/100 km — possible partial fill or wrong odometer.",
                                        l100));
                                }
                            }
                        }
                    }
                }
            }
        }

        var priceSamples = rows
            .Where(x => x.Liters > 0.01m)
            .Select(x => x.Cost / x.Liters)
            .OrderBy(x => x)
            .ToList();
        var medianPrice = MedianDecimal(priceSamples);
        if (medianPrice is { } mp && priceSamples.Count >= 6)
        {
            foreach (var x in rows)
            {
                if (x.Liters <= 0.01m) continue;
                var ppl = x.Cost / x.Liters;
                if (ppl > mp * 1.4m)
                {
                    anomalies.Add(new FuelAnomalyDto(
                        "PriceAboveTypical",
                        x.Id,
                        x.VehicleId,
                        x.PlateNumber,
                        x.FilledAtUtc,
                        $"{ppl:F3} per liter vs fleet median {mp:F3}.",
                        ppl));
                }
                else if (ppl < mp * 0.65m)
                {
                    anomalies.Add(new FuelAnomalyDto(
                        "PriceBelowTypical",
                        x.Id,
                        x.VehicleId,
                        x.PlateNumber,
                        x.FilledAtUtc,
                        $"{ppl:F3} per liter vs fleet median {mp:F3}.",
                        ppl));
                }
            }
        }

        var distinctAnomalies = anomalies
            .GroupBy(a => (a.Kind, a.FuelLogId, a.Detail))
            .Select(g => g.First())
            .OrderBy(a => a.PlateNumber)
            .ThenBy(a => a.FilledAtUtc)
            .ToList();

        return new FuelInsightsDto(segments, distinctAnomalies, spend);
    }

    private sealed record LogRow(
        Guid Id,
        Guid VehicleId,
        string PlateNumber,
        decimal Liters,
        decimal Cost,
        int? OdometerKm,
        DateTime FilledAtUtc);

    private static decimal? Median(List<decimal> sortedOrAny)
    {
        if (sortedOrAny.Count == 0) return null;
        var s = sortedOrAny.OrderBy(x => x).ToList();
        var m = s.Count / 2;
        return s.Count % 2 == 0 ? (s[m - 1] + s[m]) / 2m : s[m];
    }

    private static decimal? MedianDecimal(List<decimal> sorted)
    {
        if (sorted.Count == 0) return null;
        var m = sorted.Count / 2;
        return sorted.Count % 2 == 0 ? (sorted[m - 1] + sorted[m]) / 2m : sorted[m];
    }
}
