using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using FleetManagement.Api.Alerts;
using FleetManagement.Api.Services;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FleetManagement.Api.Telematics;

public sealed class TeltonikaTcpListenerHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TeltonikaListenerOptions _options;
    private readonly ILogger<TeltonikaTcpListenerHostedService> _logger;

    public TeltonikaTcpListenerHostedService(
        IServiceScopeFactory scopeFactory,
        IOptions<TeltonikaListenerOptions> options,
        ILogger<TeltonikaTcpListenerHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Teltonika TCP listener is disabled (Teltonika:Enabled=false).");
            return;
        }

        var listener = new TcpListener(IPAddress.Any, _options.ListenPort);
        listener.Start();
        _logger.LogInformation("Teltonika TCP listener started on port {Port} (Codec 8 / 8E).", _options.ListenPort);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var client = await listener.AcceptTcpClientAsync(stoppingToken);
                client.NoDelay = true;
                _ = HandleClientAsync(client, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            /* shut down */
        }
        finally
        {
            listener.Stop();
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        var remote = client.Client.RemoteEndPoint?.ToString() ?? "?";
        try
        {
            using var _ = ct.Register(() => client.Dispose());
            await using var stream = client.GetStream();
            var pipe = new byte[8192];
            var (ok, imei) = await ReadImeiAsync(stream, pipe, ct);
            if (!ok)
            {
                _logger.LogWarning("Teltonika IMEI handshake failed from {Remote}", remote);
                return;
            }

            imei = new string(imei.Where(char.IsAsciiDigit).ToArray());
            if (imei.Length is < 14 or > 20)
            {
                _logger.LogWarning("Teltonika invalid IMEI from {Remote}", remote);
                return;
            }

            await stream.WriteAsync(new byte[] { 0x01 }, ct);
            _logger.LogDebug("Teltonika IMEI {Imei} accepted from {Remote}", imei, remote);

            var buffer = new List<byte>(4096);
            int read;
            while ((read = await stream.ReadAsync(pipe.AsMemory(0, pipe.Length), ct)) > 0)
            {
                buffer.AddRange(pipe.AsSpan(0, read).ToArray());
                while (TryExtractPacket(buffer, out var packet))
                {
                    if (!TeltonikaAvlParser.TryParsePacket(packet, _options.VerifyCrc, out var points, out var err))
                    {
                        _logger.LogWarning("Teltonika AVL parse error from {Remote}: {Error}", remote, err);
                        continue;
                    }

                    var accepted = await PersistAsync(imei, points, ct);
                    await WriteAckAsync(stream, accepted, ct);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            /* shutdown */
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Teltonika client {Remote} error", remote);
        }
    }

    private static bool TryExtractPacket(List<byte> acc, out byte[] packet)
    {
        packet = Array.Empty<byte>();
        while (true)
        {
            while (acc.Count >= 8)
            {
                if (acc[0] == 0 && acc[1] == 0 && acc[2] == 0 && acc[3] == 0)
                    break;
                acc.RemoveAt(0);
            }

            if (acc.Count < 8)
                return false;

            var l = (acc[4] << 24) | (acc[5] << 16) | (acc[6] << 8) | acc[7];
            if (l is < 5 or > 4096)
            {
                acc.RemoveAt(0);
                continue;
            }

            var total = 8 + l + 2;
            if (acc.Count < total)
                return false;

            packet = acc.Take(total).ToArray();
            acc.RemoveRange(0, total);
            return true;
        }
    }

    private static async Task<(bool Ok, string Imei)> ReadImeiAsync(NetworkStream stream, byte[] scratch,
        CancellationToken ct)
    {
        if (await stream.ReadAsync(scratch.AsMemory(0, 2), ct) != 2)
            return (false, "");
        var len = (scratch[0] << 8) | scratch[1];
        if (len is <= 0 or > 32)
            return (false, "");
        if (await stream.ReadAsync(scratch.AsMemory(0, len), ct) != len)
            return (false, "");
        return (true, Encoding.ASCII.GetString(scratch, 0, len));
    }

    private static async Task WriteAckAsync(NetworkStream stream, int accepted, CancellationToken ct)
    {
        var b = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(b, accepted);
        await stream.WriteAsync(b.AsMemory(0, 4), ct);
    }

    private async Task<int> PersistAsync(string imei, IReadOnlyList<TeltonikaGpsRecord> points, CancellationToken ct)
    {
        if (points.Count == 0)
            return 0;

        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var ingestion = scope.ServiceProvider.GetRequiredService<VehicleGpsIngestionService>();
        var alerts = scope.ServiceProvider.GetRequiredService<FleetAlertEvaluationService>();

        var vehicle = await db.Vehicles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(v => v.TelematicsImei == imei, ct);
        if (vehicle == null)
        {
            _logger.LogWarning("Teltonika: no vehicle with TelematicsImei={Imei}", imei);
            return 0;
        }

        var count = await ingestion.IngestAsync(db, alerts, vehicle, points, ct);
        if (count > 0)
            _logger.LogInformation("Teltonika: stored {Count} point(s) for IMEI {Imei} vehicle {VehicleId}", count, imei,
                vehicle.Id);
        return count;
    }
}
