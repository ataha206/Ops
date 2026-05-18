namespace FleetManagement.Api.LiveKit;

public sealed class LiveKitOptions
{
    public const string SectionName = "LiveKit";

    /// <summary>WebSocket URL للعميل، غالباً ws:// للأجهزة/التطوير المحلي.</summary>
    public string Url { get; set; } = "";

    /// <summary>
    /// عنوان wss:// للمتصفحات عندما تُفتح الواجهة عبر HTTPS (يُفعّل مع <c>preferSecureWebSocket</c> في طلب التوكن).
    /// يتطلب TLS أمام LiveKit (nginx/Caddy إلخ). إن وُجدت فقط <see cref="Url"/> بـ wss يُستخدم تلقائياً.
    /// </summary>
    public string SecureUrl { get; set; } = "";

    /// <summary>مفتاح الـ API كما في livekit.yaml → keys</summary>
    public string ApiKey { get; set; } = "";

    /// <summary>السر المقابل لنفس المفتاح (لا يُعرَف للعميل)</summary>
    public string ApiSecret { get; set; } = "";

    /// <summary>صلاحية توكن LiveKit بالدقائق</summary>
    public int TokenValidMinutes { get; set; } = 60;
}
