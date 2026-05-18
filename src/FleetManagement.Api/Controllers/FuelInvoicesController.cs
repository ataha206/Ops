using FleetManagement.Application.Abstractions;
using FleetManagement.Domain.Entities;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/fuel-invoices")]
public sealed class FuelInvoicesController : ControllerBase
{
    private readonly FleetDbContext _db;
    private readonly ITenantContext _tenant;

    public FuelInvoicesController(FleetDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public sealed record FuelInvoiceRowDto(
        Guid Id,
        string InvoiceNumber,
        string? SupplierName,
        DateTime IssuedAtUtc,
        decimal TotalAmount,
        string? Notes,
        DateTime CreatedAtUtc);

    public sealed record UpsertFuelInvoiceRequest(
        string InvoiceNumber,
        string? SupplierName,
        DateTime IssuedAtUtc,
        decimal TotalAmount,
        string? Notes);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<FuelInvoiceRowDto>>> List(CancellationToken cancellationToken)
    {
        var items = await _db.FuelInvoices
            .AsNoTracking()
            .OrderByDescending(i => i.IssuedAtUtc)
            .Select(i => new FuelInvoiceRowDto(
                i.Id,
                i.InvoiceNumber,
                i.SupplierName,
                i.IssuedAtUtc,
                i.TotalAmount,
                i.Notes,
                i.CreatedAtUtc))
            .ToListAsync(cancellationToken);
        return Ok(items);
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPost]
    public async Task<ActionResult<FuelInvoiceRowDto>> Create(
        [FromBody] UpsertFuelInvoiceRequest request,
        CancellationToken cancellationToken)
    {
        if (request.TotalAmount < 0)
            return BadRequest("TotalAmount must not be negative.");

        var tenantId = _tenant.TenantId!.Value;
        var inv = new FuelInvoice
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            InvoiceNumber = request.InvoiceNumber.Trim(),
            SupplierName = string.IsNullOrWhiteSpace(request.SupplierName) ? null : request.SupplierName.Trim(),
            IssuedAtUtc = request.IssuedAtUtc,
            TotalAmount = request.TotalAmount,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            CreatedAtUtc = DateTime.UtcNow,
        };
        _db.FuelInvoices.Add(inv);
        await _db.SaveChangesAsync(cancellationToken);
        return Ok(new FuelInvoiceRowDto(
            inv.Id,
            inv.InvoiceNumber,
            inv.SupplierName,
            inv.IssuedAtUtc,
            inv.TotalAmount,
            inv.Notes,
            inv.CreatedAtUtc));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<FuelInvoiceRowDto>> Update(
        Guid id,
        [FromBody] UpsertFuelInvoiceRequest request,
        CancellationToken cancellationToken)
    {
        if (request.TotalAmount < 0)
            return BadRequest("TotalAmount must not be negative.");

        var inv = await _db.FuelInvoices.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (inv == null) return NotFound();

        inv.InvoiceNumber = request.InvoiceNumber.Trim();
        inv.SupplierName = string.IsNullOrWhiteSpace(request.SupplierName) ? null : request.SupplierName.Trim();
        inv.IssuedAtUtc = request.IssuedAtUtc;
        inv.TotalAmount = request.TotalAmount;
        inv.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        await _db.SaveChangesAsync(cancellationToken);
        return Ok(new FuelInvoiceRowDto(
            inv.Id,
            inv.InvoiceNumber,
            inv.SupplierName,
            inv.IssuedAtUtc,
            inv.TotalAmount,
            inv.Notes,
            inv.CreatedAtUtc));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var inv = await _db.FuelInvoices.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (inv == null) return NotFound();

        var inUse = await _db.FuelLogs.AnyAsync(f => f.FuelInvoiceId == id, cancellationToken);
        if (inUse)
            return BadRequest("Invoice is linked to fuel logs; unlink them first.");

        _db.FuelInvoices.Remove(inv);
        await _db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
