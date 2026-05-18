using System.Net;
using System.Net.Sockets;

namespace FleetManagement.Api;

internal static class DevelopmentCors
{
    /// <summary>IPv4 private ranges (RFC1918 + CGNAT) for dev: open Angular via http://192.168.x.x:4200.</summary>
    internal static bool IsPrivateLanHost(string host)
    {
        if (!IPAddress.TryParse(host, out var ip)) return false;
        if (ip.AddressFamily != AddressFamily.InterNetwork) return false;
        var b = ip.GetAddressBytes();
        if (b[0] == 10) return true;
        if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;
        if (b[0] == 192 && b[1] == 168) return true;
        if (b[0] == 100 && b[1] >= 64 && b[1] <= 127) return true;
        return false;
    }
}
