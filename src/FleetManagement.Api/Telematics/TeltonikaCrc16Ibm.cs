namespace FleetManagement.Api.Telematics;

/// <summary>Teltonika uses CRC-16/IBM over Codec ID … second Number of Data (wiki).</summary>
public static class TeltonikaCrc16Ibm
{
    public static ushort Compute(ReadOnlySpan<byte> data)
    {
        ushort crc = 0xFFFF;
        for (var i = 0; i < data.Length; i++)
        {
            crc ^= data[i];
            for (var j = 0; j < 8; j++)
            {
                if ((crc & 1) != 0)
                    crc = (ushort)((crc >> 1) ^ 0xA001);
                else
                    crc >>= 1;
            }
        }
        return crc;
    }
}
