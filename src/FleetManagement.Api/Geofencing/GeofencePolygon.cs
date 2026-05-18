using System.Text.Json;

namespace FleetManagement.Api.Geofencing;

public static class GeofencePolygon
{
    public sealed record LatLng(double Latitude, double Longitude);

    public static bool TryParseRing(string polygonJson, out List<LatLng> ring, out string? error)
    {
        ring = new List<LatLng>();
        error = null;
        if (string.IsNullOrWhiteSpace(polygonJson))
        {
            error = "polygon is empty.";
            return false;
        }

        try
        {
            var raw = JsonSerializer.Deserialize<List<JsonPoint>>(polygonJson);
            if (raw == null || raw.Count < 3)
            {
                error = "polygon needs at least 3 vertices.";
                return false;
            }

            foreach (var p in raw)
            {
                if (p.Latitude is < -90 or > 90 || p.Longitude is < -180 or > 180)
                {
                    error = "invalid latitude or longitude.";
                    return false;
                }
                ring.Add(new LatLng(p.Latitude, p.Longitude));
            }

            return true;
        }
        catch (JsonException)
        {
            error = "invalid polygon JSON.";
            return false;
        }
    }

    public static string SerializeRing(IReadOnlyList<LatLng> ring) =>
        JsonSerializer.Serialize(ring.Select(p => new JsonPoint(p.Latitude, p.Longitude)));

    /// <summary>Ray casting; vertices in any order; ring treated as closed.</summary>
    public static bool PointInPolygon(double latitude, double longitude, IReadOnlyList<LatLng> ring)
    {
        if (ring.Count < 3) return false;
        var inside = false;
        for (var i = 0; i < ring.Count; i++)
        {
            var j = (i + ring.Count - 1) % ring.Count;
            var yi = ring[i].Latitude;
            var yj = ring[j].Latitude;
            var xi = ring[i].Longitude;
            var xj = ring[j].Longitude;
            if (yj == yi) continue;
            if ((yi > latitude) == (yj > latitude)) continue;
            var xIntersect = (xj - xi) * ( latitude - yi) / (yj - yi) + xi;
            if (longitude < xIntersect)
                inside = !inside;
        }
        return inside;
    }

    /// <summary>Returns first geofence id whose ring contains the point (by enumeration order).</summary>
    public static Guid? FirstContainingFence(double latitude, double longitude,
        IReadOnlyList<(Guid Id, List<LatLng> Ring)> geofences)
    {
        foreach (var g in geofences)
        {
            if (PointInPolygon(latitude, longitude, g.Ring))
                return g.Id;
        }
        return null;
    }

    private sealed record JsonPoint(double Latitude, double Longitude);
}
