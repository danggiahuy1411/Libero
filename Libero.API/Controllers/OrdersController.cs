using Libero.API.Data;
using Libero.Shared.DTOs;
using Libero.Shared.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Controllers;

[Route("api/orders")]
public sealed class OrdersController(AppDbContext db) : CustomerController(db)
{
    private IQueryable<Purchase> History(int? id = null) => Db.Orders.AsNoTracking().AsSplitQuery()
        .Where(o => o.CustomerId == CustomerId && (id == null || o.Id == id))
        .OrderByDescending(o => o.Id)
        .Select(o => new Purchase(o.Id, o.OrderDate, o.Status, o.TotalPrice, o.ReceiverName,
            o.Phone, o.ShippingAddress, o.Note, o.PaymentMethod,
            o.OrderDetails.OrderBy(d => d.BookId).Select(d =>
                new OrderLine(d.BookId, d.BookTitle, d.Quantity, d.UnitPrice)).ToList())
            {
                History = Db.OrderEvents.Where(e => e.OrderId == o.Id).OrderBy(e => e.Id)
                    .Select(e => new OrderStep(e.CreatedAt, e.Status, e.Status == "Cancelled" ? e.Reason : null)).ToList()
            });

    [HttpGet]
    public Task<List<Purchase>> List(CancellationToken ct) => History().ToListAsync(ct);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Purchase>> Detail(int id, CancellationToken ct)
    {
        var order = await History(id).SingleOrDefaultAsync(ct);
        return order == null ? NotFound() : order;
    }

    [HttpPost]
    public async Task<IActionResult> Checkout(CheckoutRequest request, CancellationToken ct)
    {
        await using var tx = await LockCustomer(ct);
        var lines = await MyItems.ToDictionaryAsync(i => i.BookId, ct);
        if (lines.Count == 0) return Conflict("Giỏ hàng trống.");
        var books = await Db.LockBooks(lines.Keys.ToArray(), ct);
        if (books.Count != lines.Count || books.Any(b => !b.IsActive || lines[b.Id].Quantity <= 0 ||
            lines[b.Id].Quantity > b.StockQuantity))
            return Conflict("Sách đã ngừng bán hoặc không đủ số lượng.");

        if (books.Any(b => !ShopRules.IsWholeVnd(b.Price)))
            return Conflict("Giá sách cần được nhà sách cập nhật theo đơn vị đồng.");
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
        Db.OrderEvents.Add(new OrderEvent { OrderId = order.Id, ActorId = CustomerId, Status = "Pending" });
        foreach (var book in books)
            if (!Db.Move(book, -lines[book.Id].Quantity, "Đặt hàng", order.Id))
                return Conflict("Không đủ tồn kho.");
        Db.Notify(CustomerId, "order", $"Đã đặt đơn #{order.Id}", "Đơn mua đang chờ nhà sách xác nhận.");
        await Db.NotifyRole("Staff", "order", $"Đơn mới #{order.Id}", "Mở Đơn hàng để kiểm tra và xác nhận.", ct);
        await Db.WarnLowStock(ct);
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
        if (!await Db.Restore(id, null, ct)) return Conflict("Không thể hoàn kho.");
        Db.Notify(CustomerId, "order", $"Đã hủy đơn #{id}", "Nhà sách đã ghi nhận yêu cầu hủy của bạn.");
        await Db.NotifyRole("Staff", "order", $"Khách đã hủy đơn #{id}", "Sách đã được hoàn vào kho.", ct);
        Db.OrderEvents.Add(new OrderEvent { OrderId = id, ActorId = CustomerId, Status = "Cancelled" });
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }
}
