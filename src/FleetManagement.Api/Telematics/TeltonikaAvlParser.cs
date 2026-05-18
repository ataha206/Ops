using System.Buffers.Binary;

namespace FleetManagement.Api.Telematics;

/// <summary>Parses Codec 8 (0x08) and Codec 8 Extended (0x8E) AVL payloads (TCP, after preamble + length).</summary>
public static class TeltonikaAvlParser
{
    public const byte Codec8 = 0x08;
    public const byte Codec8Extended = 0x8E;

    public static bool TryParsePacket(ReadOnlySpan<byte> packet, bool verifyCrc, out IReadOnlyList<TeltonikaGpsRecord> records,
        out string? error)
    {
        records = Array.Empty<TeltonikaGpsRecord>();
        error = null;
        if (packet.Length < 8 + 5 + 2)
        {
            error = "packet too short";
            return false;
        }

        if (packet[0] != 0 || packet[1] != 0 || packet[2] != 0 || packet[3] != 0)
        {
            error = "invalid preamble";
            return false;
        }

        var dataLen = BinaryPrimitives.ReadInt32BigEndian(packet.Slice(4, 4));
        if (dataLen < 5 || dataLen > 4096)
        {
            error = "invalid data length";
            return false;
        }

        if (packet.Length < 8 + dataLen + 2)
        {
            error = "incomplete packet";
            return false;
        }

        var crcPayload = packet.Slice(8, dataLen);
        var crcExpected = BinaryPrimitives.ReadUInt16BigEndian(packet.Slice(8 + dataLen, 2));
        if (verifyCrc && TeltonikaCrc16Ibm.Compute(crcPayload) != crcExpected)
        {
            error = "crc mismatch";
            return false;
        }

        var codec = crcPayload[0];
        if (codec != Codec8 && codec != Codec8Extended)
        {
            error = $"unsupported codec 0x{codec:X2}";
            return false;
        }

        var n1 = crcPayload[1];
        if (n1 == 0)
        {
            records = Array.Empty<TeltonikaGpsRecord>();
            return true;
        }

        var pos = 2;
        var list = new List<TeltonikaGpsRecord>(n1);
        for (var i = 0; i < n1; i++)
        {
            if (!TryParseSingleRecord(crcPayload, codec, ref pos, out var rec, out var err2))
            {
                error = err2;
                return false;
            }
            list.Add(rec);
        }

        if (pos >= crcPayload.Length)
        {
            error = "missing number of data 2";
            return false;
        }

        var n2 = crcPayload[pos];
        if (n2 != n1)
        {
            error = "number of data 1/2 mismatch";
            return false;
        }

        records = list;
        return true;
    }

    private static bool TryParseSingleRecord(ReadOnlySpan<byte> buf, byte codec, ref int pos, out TeltonikaGpsRecord record,
        out string? error)
    {
        record = default!;
        error = null;
        // Timestamp 8 + Priority 1 + GPS 15
        if (pos + 24 > buf.Length)
        {
            error = "truncated avl record";
            return false;
        }

        var tsRaw = BinaryPrimitives.ReadUInt64BigEndian(buf.Slice(pos, 8));
        pos += 8;
        pos++; // priority
        var lon = BinaryPrimitives.ReadInt32BigEndian(buf.Slice(pos, 4)) / 10_000_000.0;
        pos += 4;
        var lat = BinaryPrimitives.ReadInt32BigEndian(buf.Slice(pos, 4)) / 10_000_000.0;
        pos += 4;
        pos += 2; // altitude
        var angleRaw = BinaryPrimitives.ReadUInt16BigEndian(buf.Slice(pos, 2));
        pos += 2;
        pos++; // satellites
        var speed = BinaryPrimitives.ReadUInt16BigEndian(buf.Slice(pos, 2));
        pos += 2;

        DateTime tUtc;
        try
        {
            tUtc = DateTimeOffset.FromUnixTimeMilliseconds((long)tsRaw).UtcDateTime;
        }
        catch
        {
            error = "invalid timestamp";
            return false;
        }

        var speedKph = speed > 0 ? (int?)speed : null;
        var headingDeg = DecodeTeltonikaCourseDegrees(angleRaw);
        int? batteryPercent = null;
        var ioOk = codec == Codec8
            ? TryConsumeIoCodec8(buf, ref pos, ref batteryPercent, out error)
            : TryConsumeIoCodec8Extended(buf, ref pos, ref batteryPercent, out error);
        if (!ioOk)
            return false;

        record = new TeltonikaGpsRecord(lat, lon, tUtc, speedKph, headingDeg, batteryPercent);
        return true;
    }

    private static bool TryConsumeIoCodec8(ReadOnlySpan<byte> buf, ref int pos, ref int? batteryPercent, out string? error)
    {
        error = null;
        if (pos + 3 > buf.Length)
        {
            error = "io codec8 header";
            return false;
        }

        pos++; // event io id 1 byte
        _ = buf[pos++]; // n total
        var n1 = buf[pos++];
        for (var i = 0; i < n1; i++)
        {
            if (pos + 2 > buf.Length)
            {
                error = "io n1";
                return false;
            }

            var ioId = buf[pos++];
            var val = buf[pos++];
            if (ioId is 113 or 48)
            {
                var pct = Math.Clamp((int)val, 0, 100);
                batteryPercent ??= pct;
            }
        }

        if (pos + 1 > buf.Length)
        {
            error = "io n2 count";
            return false;
        }
        var n2 = buf[pos++];
        for (var i = 0; i < n2; i++)
        {
            if (pos + 3 > buf.Length)
            {
                error = "io n2";
                return false;
            }
            pos += 3;
        }

        if (pos + 1 > buf.Length)
        {
            error = "io n4 count";
            return false;
        }
        var n4 = buf[pos++];
        for (var i = 0; i < n4; i++)
        {
            if (pos + 5 > buf.Length)
            {
                error = "io n4";
                return false;
            }
            pos += 5;
        }

        if (pos + 1 > buf.Length)
        {
            error = "io n8 count";
            return false;
        }
        var n8 = buf[pos++];
        for (var i = 0; i < n8; i++)
        {
            if (pos + 9 > buf.Length)
            {
                error = "io n8";
                return false;
            }
            pos += 9;
        }

        return true;
    }

    /// <summary>
    /// Codec 8 GPS "Angle": commonly hundredths of a degree (0–36000). Values 0–360 are treated as whole degrees for simple senders.
    /// </summary>
    private static double? DecodeTeltonikaCourseDegrees(ushort angleRaw)
    {
        if (angleRaw == ushort.MaxValue)
            return null;
        double deg = angleRaw <= 360 ? angleRaw : angleRaw <= 36_000 ? angleRaw / 100.0 : angleRaw % 360;
        deg %= 360;
        if (deg < 0)
            deg += 360;
        return deg;
    }

    private static bool TryConsumeIoCodec8Extended(ReadOnlySpan<byte> buf, ref int pos, ref int? batteryPercent,
        out string? error)
    {
        error = null;
        if (pos + 2 > buf.Length)
        {
            error = "io8e event";
            return false;
        }
        pos += 2; // event io id

        if (pos + 2 > buf.Length)
        {
            error = "io8e ntotal";
            return false;
        }
        _ = BinaryPrimitives.ReadUInt16BigEndian(buf.Slice(pos, 2));
        pos += 2;

        if (pos + 2 > buf.Length)
        {
            error = "io8e n1c";
            return false;
        }
        var n1 = BinaryPrimitives.ReadUInt16BigEndian(buf.Slice(pos, 2));
        pos += 2;
        for (var i = 0; i < n1; i++)
        {
            if (pos + 3 > buf.Length)
            {
                error = "io8e n1";
                return false;
            }

            var ioId = BinaryPrimitives.ReadUInt16BigEndian(buf.Slice(pos, 2));
            var val = buf[pos + 2];
            pos += 3;
            if (ioId is 113 or 48)
            {
                var pct = Math.Clamp((int)val, 0, 100);
                batteryPercent ??= pct;
            }
        }

        if (pos + 2 > buf.Length)
        {
            error = "io8e n2c";
            return false;
        }
        var n2 = BinaryPrimitives.ReadUInt16BigEndian(buf.Slice(pos, 2));
        pos += 2;
        for (var i = 0; i < n2; i++)
        {
            if (pos + 4 > buf.Length)
            {
                error = "io8e n2";
                return false;
            }
            pos += 4;
        }

        if (pos + 2 > buf.Length)
        {
            error = "io8e n4c";
            return false;
        }
        var n4 = BinaryPrimitives.ReadUInt16BigEndian(buf.Slice(pos, 2));
        pos += 2;
        for (var i = 0; i < n4; i++)
        {
            if (pos + 6 > buf.Length)
            {
                error = "io8e n4";
                return false;
            }
            pos += 6;
        }

        if (pos + 2 > buf.Length)
        {
            error = "io8e n8c";
            return false;
        }
        var n8 = BinaryPrimitives.ReadUInt16BigEndian(buf.Slice(pos, 2));
        pos += 2;
        for (var i = 0; i < n8; i++)
        {
            if (pos + 10 > buf.Length)
            {
                error = "io8e n8";
                return false;
            }
            pos += 10;
        }

        if (pos + 2 > buf.Length)
        {
            error = "io8e nxc";
            return false;
        }
        var nx = BinaryPrimitives.ReadUInt16BigEndian(buf.Slice(pos, 2));
        pos += 2;
        for (var j = 0; j < nx; j++)
        {
            if (pos + 4 > buf.Length)
            {
                error = "io8e nx hdr";
                return false;
            }
            pos += 2; // io id
            var xLen = BinaryPrimitives.ReadUInt16BigEndian(buf.Slice(pos, 2));
            pos += 2;
            if (pos + xLen > buf.Length)
            {
                error = "io8e nx val";
                return false;
            }
            pos += xLen;
        }

        return true;
    }
}
