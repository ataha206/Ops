namespace FleetManagement.Api.Telematics;

public sealed class TeltonikaListenerOptions
{
    public const string SectionName = "Teltonika";

    /// <summary>When false, the TCP listener is not started.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>TCP port for device connections (Codec 8 / 8 Extended).</summary>
    public int ListenPort { get; set; } = 5027;

    /// <summary>When true, CRC-16/IBM is verified; invalid packets are skipped.</summary>
    public bool VerifyCrc { get; set; }
}
