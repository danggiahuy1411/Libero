using Libero.API.Data;
using Libero.Shared.DTOs;
using Libero.Shared.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Controllers;

[Route("api/orders")]
public sealed class OrdersController(AppDbContext db) : CustomerController(db)
{
    private IQueryable<Purchase> History(int? id = null) => Db.Orders.AsNoTracking()
        .Where(o => o.CustomerId == CustomerId && (id == null || o.Id == id))
        .OrderByDescending(o => o.Id)
        .Select(o => new Purchase(o.Id, o.OrderDate, o.Status, o.TotalPrice, o.ReceiverName,
            o.Phone, o.ShippingAddress, o.Note, o.PaymentMethod,
            o.OrderDetails.OrderBy(d => d.BookId).Select(d =>
                new OrderLine(d.BookId, d.BookTitle, d.Quantity, d.UnitPrice)).ToList()));

    [HttpGet]
    public Task<List<Purchase>> List(CancellationToken ct) => History().ToListAsync(ct);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Purchase>> Detail(int id, CancellationToken ct)
    {
        var order = await History(id).SingleOrDefaultAsync(ct);
        return order == null ? NotFound() : order;
    }

    // Always acquire stock locks in book ID order, even when carts were filled in a different order.
    private Task<List<Book>> LockBooks(int[] ids, CancellationToken ct) =>
        Db.Books.FromSqlInterpolated($"""
            SELECT * FROM "Books" WHERE "Id" = ANY({ids}) ORDER BY "Id" FOR UPDATE
            """).ToListAsync(ct);

    [HttpPost]
    public async Task<IActionResult> Checkout(CheckoutRequest request, CancellationToken ct)
    {
        await using var tx = await LockCustomer(ct);
        var lines = await MyItems.ToDictionaryAsync(i => i.BookId, ct);
        if (lines.Count == 0) return Conflict("Giỏ hàng trống.");
        var books = await LockBooks(lines.Keys.ToArray(), ct);
        if (books.Count != lines.Count || books.Any(b => !b.IsActive || lines[b.Id].Quantity <= 0 ||
            lines[b.Id].Quantity > b.StockQuantity))
            return Conflict("Sách đã ngừng bán hoặc không đủ số lượng.");

        var quote = books.Select(b => new QuoteLine(b.Id, lines[b.Id].Quantity, b.Price)).ToList();
        if (request.Items.Any(i => i == null) || !quote.SequenceEqual(request.Items.OrderBy(i => i.BookId)))
            return Conflict("Giá hoặc giỏ hàng đã thay đổi. Vui lòng kiểm tra lại.");

        var order = new Order
        {
            CustomerId = CustomerId, OrderDate = DateTime.UtcNow,
            ReceiverName = request.ReceiverName.Trim(), Phone = request.Phone,
            ShippingAddress = request.ShippingAddress.Trim(), Note = request.Note?.Trim(),
            TotalPrice = quote.Sum(i => i.Quantity * i.UnitPrice),
            OrderDetails = books.Select(b => new OrderDetail
            {
                BookId = b.Id, BookTitle = b.Title, Quantity = lines[b.Id].Quantity, UnitPrice = b.Price
            }).ToList()
        };
        Db.Orders.Add(order);
        await Db.SaveChangesAsync(ct);
        foreach (var book in books) MoveStock(book, -lines[book.Id].Quantity, order.Id);
        Db.CartItems.RemoveRange(lines.Values);
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return CreatedAtAction(nameof(Detail), new { id = order.Id }, order.Id);
    }

    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        await using var tx = await LockCustomer(ct);
        var owned = Db.Orders.Where(o => o.Id == id && o.CustomerId == CustomerId);
        if (!await owned.AnyAsync(ct)) return NotFound();
        var changed = await owned.Where(o => o.Status == "Pending")
            .ExecuteUpdateAsync(set => set.SetProperty(o => o.Status, "Cancelled"), ct);
        if (changed == 0) return Conflict("Chỉ hủy được đơn đang chờ xác nhận.");
        var quantities = await Db.OrderDetails.Where(d => d.OrderId == id)
            .GroupBy(d => d.BookId).ToDictionaryAsync(g => g.Key, g => g.Sum(d => d.Quantity), ct);
        foreach (var book in await LockBooks(quantities.Keys.ToArray(), ct))
            MoveStock(book, quantities[book.Id], id);
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    private void MoveStock(Book book, int delta, int orderId)
    {
        book.StockQuantity = checked(book.StockQuantity + delta);
        Db.InventoryLogs.Add(new InventoryLog
        {
            BookID = book.Id, OrderId = orderId, ChangeQuantity = delta,
            Reason = delta < 0 ? "Đặt hàng" : "Hủy đơn", CreatedAt = DateTime.UtcNow
        });
    }
}
