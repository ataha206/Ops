using FleetManagement.Domain.Enums;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/reference-data/system-lists")]
public sealed class TenantSystemListsController : ControllerBase
{
    private readonly FleetDbContext _db;

    public TenantSystemListsController(FleetDbContext db)
    {
        _db = db;
    }

    public sealed record SystemListItemOptionDto(
        Guid Id,
        Guid? ParentId,
        string? Code,
        string Name,
        string? NameEn,
        int? YearValue,
        int SortOrder);

    /// <summary>Read-only lists for vehicle forms and driver license class (platform-managed).</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SystemListItemOptionDto>>> List(
        [FromQuery] SystemListCategory category,
        [FromQuery] Guid? parentId,
        CancellationToken cancellationToken)
    {
        var q = _db.SystemListItems.AsNoTracking().Where(x => x.IsActive && x.Category == category);
        if (parentId.HasValue)
            q = q.Where(x => x.ParentId == parentId);
        var items = await q
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Name)
            .Select(x => new SystemListItemOptionDto(x.Id, x.ParentId, x.Code, x.Name, x.NameEn, x.YearValue, x.SortOrder))
            .ToListAsync(cancellationToken);
        return Ok(items);
    }
}
