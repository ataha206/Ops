using FleetManagement.Application.Abstractions;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/config")]
public sealed class TenantUiConfigController : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly FleetDbContext _db;
    private readonly ITenantContext _tenant;

    public TenantUiConfigController(IConfiguration configuration, FleetDbContext db, ITenantContext tenant)
    {
        _configuration = configuration;
        _db = db;
        _tenant = tenant;
    }

    public sealed record TenantUiConfigDto(
        string CurrencyCode,
        string? CurrencySymbol,
        string GoogleMapsApiKey);

    [HttpGet("ui")]
    public async Task<ActionResult<TenantUiConfigDto>> Ui(CancellationToken cancellationToken)
    {
        var tid = _tenant.TenantId!.Value;
        var t = await _db.Tenants.AsNoTracking().FirstOrDefaultAsync(x => x.Id == tid, cancellationToken);
        if (t == null)
        {
            return NotFound(
                "Tenant not found for this token. After a database reset, sign out and sign in again so the token matches the current organization.");
        }

        var key = _configuration["GoogleMaps:ApiKey"] ?? "";
        return Ok(new TenantUiConfigDto(t.CurrencyCode, t.CurrencySymbol, key));
    }
}
