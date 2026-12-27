using System.Security.Claims;
using Libero.API.Data;
using Libero.Shared.DTOs;
using Libero.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Controllers;

[ApiController, Authorize(Roles = "Staff,Admin")]
[Route("api/staff")]
public sealed class WarehouseController(AppDbContext db) : ControllerBase
{
    [HttpGet("overview")]
    public async Task<Overview> Overview(CancellationToken ct)
    {
        var stock = await db.Books.Where(b => b.IsActive).GroupBy(b => 1)
            .Select(g => new
            {
                Titles = g.Count(), Units = g.Sum(b => (long)b.StockQuantity),
                Empty = g.Count(b => b.StockQuantity == 0),
                Low = g.Count(b => b.StockQuantity > 0 && b.StockQuantity <= 5)
            }).SingleOrDefaultAsync(ct);
        var counts = await db.Orders.GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, ct);
        return new Overview(stock?.Titles ?? 0, stock?.Units ?? 0, stock?.Empty ?? 0, stock?.Low ?? 0,
            counts.GetValueOrDefault("Pending"), counts.GetValueOrDefault("Confirmed"), counts.GetValueOrDefault("Shipping"),
            counts.GetValueOrDefault("DeliveryFailed"), counts.GetValueOrDefault("Returning"));
    }

    [HttpGet("categories")]
    public Task<List<CategoryChoice>> Categories(CancellationToken ct) => db.Categories.OrderBy(c => c.CategoryName)
        .Select(c => new CategoryChoice(c.Id, c.CategoryName)).ToListAsync(ct);

    [HttpGet("books")]
    public Task<List<WarehouseBook>> Books(CancellationToken ct) => db.Books.OrderByDescending(b => b.Id)
        .Select(b => new WarehouseBook(b.Id, b.Title, b.Author, b.Publisher, b.CategoryId, b.Category.CategoryName,
            b.Price, b.ImageUrl, b.Description, b.StockQuantity, b.IsActive, b.Revision)).ToListAsync(ct);

    [StaffAccess(Capability.Catalog)]
    [HttpPost("books")]
    public Task<IActionResult> Create(BookEdit body, CancellationToken ct) => Save(null, body, ct);

    [StaffAccess(Capability.Catalog)]
    [HttpPut("books/{id:int}")]
    public Task<IActionResult> Edit(int id, BookEdit body, CancellationToken ct) => Save(id, body, ct);

    private async Task<IActionResult> Save(int? id, BookEdit body, CancellationToken ct)
    {
        if (!ShopRules.IsWholeVnd(body.Price) ||
            !await db.Categories.AnyAsync(c => c.Id == body.CategoryId, ct)) return BadRequest();
        if (!string.IsNullOrWhiteSpace(body.ImageUrl) &&
            (!Uri.TryCreate(body.ImageUrl.Trim(), UriKind.Absolute, out var url) || url.Scheme != "https"))
            return BadRequest("Ảnh bìa phải dùng HTTPS.");

        var book = id == null ? new Book() : await db.Books.SingleOrDefaultAsync(b => b.Id == id, ct);
        if (book == null) return NotFound();
        if (id == null) db.Books.Add(book);
        else if (book.Revision != body.Revision) return Conflict("Sách đã thay đổi. Hãy tải lại kho.");

        book.Title = body.Title.Trim();
        book.Author = body.Author.Trim();
        book.CategoryId = body.CategoryId;
        book.Publisher = body.Publisher?.Trim();
        book.Description = body.Description?.Trim();
        book.Price = body.Price;
        book.ImageUrl = body.ImageUrl?.Trim();
        book.IsActive = body.IsActive;
        book.Revision = Guid.NewGuid();
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Conflict("Sách đã thay đổi. Hãy tải lại kho."); }
        return Ok(book.Id);
    }

    [StaffAccess(Capability.Inventory)]
    [HttpPost("books/{id:int}/stock")]
    public async Task<IActionResult> Adjust(int id, StockChange change, CancellationToken ct)
    {
        if (change.Delta == 0) return BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var book = (await db.LockBooks([id], ct)).SingleOrDefault();
        if (book == null) return NotFound();
        if (book.Revision != change.Revision) return Conflict("Số liệu kho đã thay đổi. Hãy tải lại kho.");
        int staffId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        if (!db.Move(book, change.Delta, change.Reason.Trim(), staffId: staffId))
            return Conflict("Số lượng tồn sau điều chỉnh không hợp lệ.");
        await db.WarnLowStock(ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [StaffAccess(Capability.Inventory)]
    [HttpGet("movements")]
    public Task<List<Movement>> Movements([FromQuery] int? bookId, CancellationToken ct) =>
        db.InventoryLogs.Where(m => bookId == null || m.BookID == bookId)
            .OrderByDescending(m => m.Id)
            .Select(m => new Movement(m.Id, m.CreatedAt, m.BookID, m.Book.Title, m.ChangeQuantity,
                m.Remaining, m.Staff == null ? null : m.Staff.Username, m.Reason, m.OrderId)).ToListAsync(ct);
}
