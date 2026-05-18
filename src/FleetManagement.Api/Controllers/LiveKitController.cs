using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json.Serialization;
using FleetManagement.Api.LiveKit;
using FleetManagement.Application.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace FleetManagement.Api.Controllers;
/// <summary>إصدار توكنات LiveKit للـ PTT بعد تشغيل خادم LiveKit (Docker).</summary>
[Authorize]
[ApiController]
[Route("api/tenant/livekit")]
public sealed class LiveKitController : ControllerBase
{
    private readonly LiveKitTokenService _tokens;
    private readonly LiveKitOptions _opts;

    public LiveKitController(LiveKitTokenService tokens, IOptions<LiveKitOptions> opts)
    {
        _tokens = tokens;
        _opts = opts.Value;
    }

    public sealed class TokenRequest
    {
        [JsonPropertyName("roomName")]
        public string RoomName { get; set; } = "";

        /// <summary>عند true يُعاد عنوان <c>SecureUrl</c> أو <c>Url</c> إن كان wss (للمتصفح على HTTPS).</summary>
        [JsonPropertyName("preferSecureWebSocket")]
        public bool PreferSecureWebSocket { get; set; }
    }

    public sealed record TokenResponse(string ServerUrl, string AccessToken, int ExpiresInMinutes);

    /// <summary>
    /// يتطلب JWT مستأجر (أدمن/عضو أو سائق). اسم الغرفة يجب أن يبدأ بـ <c>ptt:{tenantId}:</c>.
    /// </summary>
    [HttpPost("token")]
    public ActionResult<TokenResponse> CreateToken([FromBody] TokenRequest body)
    {
        if (!Guid.TryParse(User.FindFirst("tenant_id")?.Value, out var tenantId))
            return Forbid();

        var isStaff = User.IsInRole(AppRoles.TenantAdmin) || User.IsInRole(AppRoles.TenantMember);
        var isDriver = Guid.TryParse(User.FindFirst("driver_id")?.Value, out _);
        if (!isStaff && !isDriver)
            return Forbid();

        if (string.IsNullOrWhiteSpace(body.RoomName) ||
            !LiveKitTokenService.IsAllowedRoomForTenant(tenantId, body.RoomName.Trim()))
            return BadRequest("Invalid room name for this tenant.");

        var roomName = body.RoomName.Trim();
        var identity = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                       ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrWhiteSpace(identity))
            return Unauthorized();

        var displayName = User.FindFirst(JwtRegisteredClaimNames.Email)?.Value ?? identity;

        var serverUrl = ResolveLiveKitServerUrl(body.PreferSecureWebSocket, out var urlError);
        if (serverUrl is null)
        {
            if (urlError == "LiveKit:Url is not configured.") return StatusCode(500, urlError);
            return BadRequest(urlError);
        }

        var jwt = _tokens.CreateAccessToken(identity, displayName, roomName);
        return Ok(new TokenResponse(serverUrl, jwt, _opts.TokenValidMinutes));
    }

    private string? ResolveLiveKitServerUrl(bool preferSecure, out string? error)
    {
        error = null;
        var url = (_opts.Url ?? "").Trim();
        if (string.IsNullOrEmpty(url))
        {
            error = "LiveKit:Url is not configured.";
            return null;
        }

        if (!preferSecure) return url;

        var secureUrl = (_opts.SecureUrl ?? "").Trim();
        if (!string.IsNullOrEmpty(secureUrl)) return secureUrl;
        if (url.StartsWith("wss:", StringComparison.OrdinalIgnoreCase)) return url;

        error =
            "HTTPS web clients need LiveKit:SecureUrl (wss:// via TLS in front of LiveKit), or use HTTP for the web app in development.";
        return null;
    }
}
