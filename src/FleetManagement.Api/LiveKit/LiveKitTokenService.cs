using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace FleetManagement.Api.LiveKit;

/// <summary>يولّد LiveKit Access Token (JWT) متوافق مع خادم LiveKit مفتوح المصدر.</summary>
public sealed class LiveKitTokenService(IOptions<LiveKitOptions> options)
{
    private readonly LiveKitOptions _options = options.Value;

    /// <param name="identity">معرف المشارك الفريد (يظهر في الغرفة)</param>
    /// <param name="name">اسم عرض اختياري</param>
    /// <param name="roomName">اسم الغرفة (يجب أن يكون مُنشأ ومقيّداً من الـ API حسب المستأجر)</param>
    public string CreateAccessToken(string identity, string? name, string roomName)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey)) throw new InvalidOperationException("LiveKit:ApiKey missing.");
        if (string.IsNullOrWhiteSpace(_options.ApiSecret)) throw new InvalidOperationException("LiveKit:ApiSecret missing.");

        var now = DateTime.UtcNow;
        var exp = now.AddMinutes(Math.Clamp(_options.TokenValidMinutes, 5, 1440));

        var videoGrant = new Dictionary<string, object?>
        {
            ["room"] = roomName,
            ["roomJoin"] = true,
            ["canPublish"] = true,
            ["canSubscribe"] = true,
            ["canPublishData"] = true,
        };

        var payload = new JwtPayload(
            issuer: _options.ApiKey,
            audience: null,
            claims: null,
            notBefore: now,
            expires: exp,
            issuedAt: now);

        payload.Add(JwtRegisteredClaimNames.Sub, identity);
        if (!string.IsNullOrWhiteSpace(name))
            payload.Add(JwtRegisteredClaimNames.Name, name);

        // LiveKit يتوقع كائناً لـ video وليس سلسلة JSON.
        payload.Add("video", videoGrant);

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.ApiSecret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(new JwtHeader(creds), payload);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>
    /// يقبل اسم غرفة يبدأ بـ <c>ptt:{tenantId}:</c> حيث يُفسَّر المعرف بأي شكل يدعمه <see cref="Guid.TryParse"/>
    /// (مع أو بدون شرطات)، ليطابق JWT واستجابة تسجيل الدخول والعميل.
    /// </summary>
    public static bool IsAllowedRoomForTenant(Guid tenantId, string roomName)
    {
        if (string.IsNullOrWhiteSpace(roomName) || roomName.Length > 200) return false;
        if (!roomName.StartsWith("ptt:", StringComparison.OrdinalIgnoreCase)) return false;
        var afterPtt = roomName.AsSpan(4);
        var sep = afterPtt.IndexOf(':');
        if (sep <= 0) return false;
        var tenantSegment = afterPtt[..sep];
        if (!Guid.TryParse(tenantSegment, out var parsed) || parsed != tenantId) return false;
        return true;
    }
}
