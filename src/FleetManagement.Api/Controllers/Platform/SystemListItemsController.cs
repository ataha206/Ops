using FleetManagement.Domain.Entities;
using FleetManagement.Domain.Enums;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers.Platform;

[Authorize(Policy = "Platform")]
[ApiController]
[Route("api/platform/system-list-items")]
public sealed class SystemListItemsController : ControllerBase
{
    private readonly FleetDbContext _db;

    public SystemListItemsController(FleetDbContext db)
    {
        _db = db;
    }

    public sealed record SystemListItemDto(
        Guid Id,
        SystemListCategory Category,
        Guid? ParentId,
        string? Code,
        string Name,
        string? NameEn,
        int? YearValue,
        int SortOrder,
        bool IsActive);

    public sealed record UpsertSystemListItemRequest(
        SystemListCategory Category,
        Guid? ParentId,
        string? Code,
        string Name,
        string? NameEn,
        int? YearValue,
        int SortOrder,
        bool IsActive);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SystemListItemDto>>> List(
        [FromQuery] SystemListCategory? category,
        CancellationToken cancellationToken)
    {
        var q = _db.SystemListItems.AsNoTracking();
        if (category.HasValue)
            q = q.Where(x => x.Category == category.Value);
        var items = await q.OrderBy(x => x.Category).ThenBy(x => x.SortOrder).ThenBy(x => x.Name)
            .Select(x => new SystemListItemDto(
                x.Id,
                x.Category,
                x.ParentId,
                x.Code,
                x.Name,
                x.NameEn,
                x.YearValue,
                x.SortOrder,
                x.IsActive))
            .ToListAsync(cancellationToken);
        return Ok(items);
    }

    [HttpPost]
    public async Task<ActionResult<SystemListItemDto>> Create(
        [FromBody] UpsertSystemListItemRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest("Name is required.");
        var e = new SystemListItem
        {
            Id = Guid.NewGuid(),
            Category = request.Category,
            ParentId = request.ParentId,
            Code = string.IsNullOrWhiteSpace(request.Code) ? null : request.Code.Trim(),
            Name = request.Name.Trim(),
            NameEn = string.IsNullOrWhiteSpace(request.NameEn) ? null : request.NameEn.Trim(),
            YearValue = request.YearValue,
            SortOrder = request.SortOrder,
            IsActive = request.IsActive,
            CreatedAtUtc = DateTime.UtcNow,
        };
        _db.SystemListItems.Add(e);
        await _db.SaveChangesAsync(cancellationToken);
        return Ok(new SystemListItemDto(e.Id, e.Category, e.ParentId, e.Code, e.Name, e.NameEn, e.YearValue, e.SortOrder, e.IsActive));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<SystemListItemDto>> Update(
        Guid id,
        [FromBody] UpsertSystemListItemRequest request,
        CancellationToken cancellationToken)
    {
        var e = await _db.SystemListItems.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (e == null)
            return NotFound();
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest("Name is required.");
        e.Category = request.Category;
        e.ParentId = request.ParentId;
        e.Code = string.IsNullOrWhiteSpace(request.Code) ? null : request.Code.Trim();
        e.Name = request.Name.Trim();
        e.NameEn = string.IsNullOrWhiteSpace(request.NameEn) ? null : request.NameEn.Trim();
        e.YearValue = request.YearValue;
        e.SortOrder = request.SortOrder;
        e.IsActive = request.IsActive;
        await _db.SaveChangesAsync(cancellationToken);
        return Ok(new SystemListItemDto(e.Id, e.Category, e.ParentId, e.Code, e.Name, e.NameEn, e.YearValue, e.SortOrder, e.IsActive));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var e = await _db.SystemListItems.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (e == null)
            return NotFound();
        var childCount = await _db.SystemListItems.CountAsync(x => x.ParentId == id, cancellationToken);
        if (childCount > 0)
            return Conflict("Remove or reassign child items first.");
        _db.SystemListItems.Remove(e);
        await _db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
