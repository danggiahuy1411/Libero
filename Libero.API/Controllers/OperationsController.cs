using System.Security.Claims;
using Libero.API.Data;
using Libero.Shared.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Controllers;

[ApiController, Route("api/operations"), Authorize(Roles="Staff,Admin")]
public sealed class OperationsController(AppDbContext db) : ControllerBase
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [StaffAccess(Capability.Purchasing)]
    [HttpGet("suppliers")]
    public Task<List<Supplier>> Suppliers() => db.Suppliers.OrderBy(s => s.Name).ToListAsync();

    [HttpPut("suppliers"), Authorize(Roles="Admin")]
    public async Task<IActionResult> Save(Supplier input, CancellationToken ct)
    {
        var supplier = input.Id == 0 ? new Supplier() : await db.Suppliers.FindAsync([input.Id],ct);
        if (supplier == null) return NotFound();
        supplier.Name = input.Name.Trim();
        supplier.Contact = input.Contact.Trim();
        supplier.Active = input.Active;
        if (supplier.Id == 0) db.Add(supplier);
        await db.SaveChangesAsync(ct);
        return Ok(supplier.Id);
    }

    [StaffAccess(Capability.Purchasing)]
    [HttpGet("stock")]
    public Task<List<StockChoice>> Search(string? q, CancellationToken ct)
    {
        var query = db.Books.AsNoTracking();
        if (int.TryParse(q,out var id)) query = query.Where(b => b.Id == id);
        else if (!string.IsNullOrWhiteSpace(q)) query = query.Where(b => b.Title.ToLower().Contains(q.ToLower()));
        return query.OrderBy(b => b.Id).Take(50).Select(b => new StockChoice(b.Id,b.Title,b.CategoryId,
            b.Category.CategoryName,b.StockQuantity,b.AverageCost)).ToListAsync(ct);
    }

    [StaffAccess(Capability.Purchasing)]
    [HttpPost("receipts")]
    public async Task<IActionResult> Receive(Receive input, CancellationToken ct)
    {
        if (input.Lines.Any(l => l == null) || input.Lines.DistinctBy(l => l.BookId).Count() != input.Lines.Count)
            return BadRequest("Mỗi sách chỉ xuất hiện một lần.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var supplier = await db.Suppliers.FromSqlInterpolated($"SELECT * FROM \"Suppliers\" WHERE \"Id\"={input.SupplierId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        if (supplier is not { Active:true }) return Conflict("Nhà cung cấp không hoạt động.");
        var number = input.Number.Trim().ToUpperInvariant();
        if (await db.Receipts.AnyAsync(r => r.SupplierId == supplier.Id && r.Number == number,ct))
            return Conflict("Số phiếu đã tồn tại.");
        var lines = input.Lines.ToDictionary(l => l.BookId);
        var books = await db.LockBooks(lines.Keys.ToArray(),ct);
        if (books.Count != lines.Count) return Conflict("Không tìm thấy sách.");
        var details = new List<string>();
        foreach (var b in books)
        {
            var line = lines[b.Id];
            if (b.StockQuantity > 0 && b.AverageCost == null && line.OpeningCost == null)
                return Conflict($"Cần khai báo vốn đầu kỳ cho sách #{b.Id}.");
            var old = b.AverageCost ?? line.OpeningCost ?? 0;
            b.AverageCost = decimal.Round((old*b.StockQuantity + (decimal)line.Quantity*line.Cost) /
                ((long)b.StockQuantity+line.Quantity), 4);
            if (!db.Move(b,line.Quantity,$"Phiếu {supplier.Id}/{number}",staffId:Actor)) return Conflict("Vượt giới hạn tồn.");
            details.Add($"#{b.Id} {b.Title} · {line.Quantity} × {line.Cost} đ · Vốn {old} → {b.AverageCost}");
        }
        var receipt = new Receipt { SupplierId=supplier.Id, SupplierName=supplier.Name, StaffId=Actor,
            Number=number, Total=input.Lines.Sum(l => (decimal)l.Quantity*l.Cost), Details=string.Join("\n",details) };
        db.Add(receipt);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(receipt.Id);
    }

    [StaffAccess(Capability.Purchasing)]
    [HttpGet("receipts")]
    public Task<List<Receipt>> Receipts(int? before, CancellationToken ct) => db.Receipts
        .Where(r => before == null || r.Id < before).OrderByDescending(r => r.Id).Take(50).ToListAsync(ct);

    [HttpGet("audit"), Authorize(Roles="Admin")]
    public Task<List<AuditEntry>> Audit(long? before, CancellationToken ct) => db.AuditEntries
        .Where(r => before == null || r.Id < before).OrderByDescending(r => r.Id).Take(100).ToListAsync(ct);

    [HttpGet("margin"), Authorize(Roles="Admin")]
    public async Task<ActionResult<Margin>> Profit(DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (from.Year < 2000 || to.Year >= 9999 || from > to || to.DayNumber-from.DayNumber > 365) return BadRequest();
        var start = from.ToDateTime(TimeOnly.MinValue,DateTimeKind.Utc).AddHours(-7);
        var end = start.AddDays(to.DayNumber-from.DayNumber+1);
        return await Gross(db,start,end,ct);
    }

    internal static async Task<Margin> Gross(AppDbContext db, DateTime start, DateTime end, CancellationToken ct)
    {
        var lines = db.OrderDetails.Where(d => db.OrderEvents.Any(e => e.OrderId == d.OrderId &&
            e.Status == "Completed" && e.CreatedAt >= start && e.CreatedAt < end))
            .Select(d => new {
                Revenue = d.Order.CaseState == "Refunded" ? 0m : d.Quantity*d.UnitPrice - d.AllocatedDiscount -
                    (d.Order.CaseState == "PartialRefund" ? d.RefundShare : 0m),
                Units = (long)d.Quantity - (!d.Order.Damaged && d.Order.CaseState == "Refunded" ? d.Quantity :
                    !d.Order.Damaged && (d.Order.CaseState == "PartialRefund" || d.Order.CaseState == "Exchanged") ? d.Requested : 0),
                d.UnitCost, Extra = d.Order.CaseState == "Exchanged" ? (long)d.Requested : 0, d.ReplacementCost
            });
        var result = await lines.GroupBy(x => 1).Select(g => new Margin(g.Sum(x => x.Revenue),
            g.Sum(x => (x.UnitCost ?? 0)*x.Units + (x.ReplacementCost ?? 0)*x.Extra),
            g.Sum(x => (x.UnitCost == null && x.Units > 0 || x.ReplacementCost == null && x.Extra > 0) ? x.Revenue : 0),
            g.Sum(x => (x.UnitCost == null ? x.Units : 0)+(x.ReplacementCost == null ? x.Extra : 0)))).SingleOrDefaultAsync(ct);
        return result ?? new Margin(0,0,0,0);
    }
}