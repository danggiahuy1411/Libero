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
                Express = o.Express, PaidOnline = o.TransactionNo != null,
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

    [HttpPost("{id:int}/reorder")]
    public async Task<IActionResult> Reorder(int id, CancellationToken ct)
    {
        await using var tx = await LockCustomer(ct);
        var lines = await Db.OrderDetails.Where(d => d.OrderId == id && d.Order.CustomerId == CustomerId)
            .ToDictionaryAsync(d => d.BookId, d => d.Quantity, ct);
        if (lines.Count == 0) return NotFound();
        var books = await Db.LockBooks(lines.Keys.ToArray(), ct);
        if (books.Count != lines.Count) return Conflict("Có sách không còn trong danh mục.");
        var cart = await Db.Carts.Include(c => c.CartItems).SingleOrDefaultAsync(c => c.UserId == CustomerId, ct);
        if (cart == null)
        {
            cart = new Cart { UserId = CustomerId };
            Db.Carts.Add(cart);
        }
        foreach (var book in books)
        {
            var item = cart.CartItems.SingleOrDefault(i => i.BookId == book.Id);
            long quantity = (long)(item?.Quantity ?? 0) + lines[book.Id];
            if (!book.IsActive || quantity > book.StockQuantity || !ShopRules.IsWholeVnd(book.Price))
                return Conflict($"Không đủ sách hoặc sách ngừng bán: {book.Title}. Giỏ hàng chưa thay đổi.");
            if (item == null) cart.CartItems.Add(new CartItem { BookId = book.Id, Quantity = (int)quantity });
            else item.Quantity = (int)quantity;
        }
        cart.UpdatedAt = DateTime.UtcNow;
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    private record BasketLine(int Id, int Category, decimal Value);

    private async Task<Pricing?> Calculate(List<BasketLine> basket, string? code, bool express, CancellationToken ct,
        Dictionary<int,decimal>? shares = null)
    {
        decimal goods = basket.Sum(l => l.Value);
        var spend = await Db.Orders.Where(o => o.CustomerId == CustomerId && o.Status == "Completed" &&
            o.CaseState != "Refunded").SumAsync(o => o.TotalPrice - o.ShippingFee - (o.CaseState == "PartialRefund" ? o.RefundAmount : 0), ct);
        int points = (int)Math.Min(int.MaxValue, spend / 10000);
        var tier = points >= 500 ? "Vàng" : points >= 100 ? "Bạc" : "Thành viên";
        decimal shipping = !express || goods >= 500000 || points >= 500 ? 0 : points >= 100 ? 15000 : 30000;
        var discount = 0m;
        if (!string.IsNullOrWhiteSpace(code))
        {
            var coupon = await Db.Promotions.SingleOrDefaultAsync(p => p.Code == code && p.Active &&
                p.EndsUtc > DateTime.UtcNow && p.Minimum <= goods, ct);
            if (coupon == null || await Db.Orders.AnyAsync(o => o.CustomerId == CustomerId &&
                o.Coupon == code && o.Status != "Cancelled", ct)) return null;
            decimal eligible = 0;
            foreach (var line in basket.OrderBy(l => l.Id))
            {
                if (coupon.BookId is int book && book != line.Id ||
                    coupon.CategoryId is int category && category != line.Category) continue;
                eligible += line.Value;
                var next = decimal.Floor(eligible * coupon.Percent / 100);
                shares?.Add(line.Id,next-discount);
                discount = next;
            }
            if (eligible == 0 || eligible < coupon.Minimum) return null;
        }
        return new Pricing(goods, discount, shipping, points, tier);
    }

    [HttpGet("quote")]
    public async Task<ActionResult<Pricing>> Quote(string? coupon, bool express, CancellationToken ct)
    {
        var goods = await MyItems.Select(i => new BasketLine(i.BookId,i.Book.CategoryId,i.Book.Price*i.Quantity)).ToListAsync(ct);
        var price = await Calculate(goods, coupon, express, ct);
        return price == null ? Conflict("Mã không hợp lệ, đã dùng hoặc chưa đủ giá trị đơn.") : price;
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

        var shares = new Dictionary<int,decimal>();
        var price = await Calculate(books.Select(b => new BasketLine(b.Id,b.CategoryId,b.Price*lines[b.Id].Quantity)).ToList(),
            request.Coupon, request.Express, ct, shares);
        if (price == null || (request.ExpectedTotal != null || request.Express || request.Coupon != null || request.Online)
            && price.Total != request.ExpectedTotal) return Conflict("Vui lòng kiểm tra lại tổng tiền và ưu đãi.");
        if (request.Online && (!Gateway.Ready(HttpContext.RequestServices.GetRequiredService<IConfiguration>())
            || price.Total < 5000 || price.Total >= 1000000000)) return Conflict("VNPAY chưa sẵn sàng hoặc số tiền không phù hợp.");
        var order = new Order
        {
            CustomerId = CustomerId, OrderDate = DateTime.UtcNow,
            ReceiverName = request.ReceiverName.Trim(), Phone = request.Phone,
            ShippingAddress = request.ShippingAddress.Trim(), Note = request.Note?.Trim(),
            TotalPrice = price.Total, ShippingFee = price.Shipping, Discount = price.Discount,
            Coupon = request.Coupon, Express = request.Express,
            PaymentMethod = request.Online ? "VNPAY" : "COD",
            PaymentRef = request.Online ? Guid.NewGuid().ToString("N") : null,
            OrderDetails = books.Select(b => new OrderDetail
            {
                UnitCost = b.AverageCost, AllocatedDiscount = shares.GetValueOrDefault(b.Id),
                BookId = b.Id, BookTitle = b.Title, Quantity = lines[b.Id].Quantity, UnitPrice = b.Price
            }).ToList()
        };
        Db.Orders.Add(order);
        await Db.SaveChangesAsync(ct);
        var email = await Db.Users.Where(u => u.Id == CustomerId).Select(u => u.VerifiedEmail).SingleAsync(ct);
        if (email != null) Db.OrderEmails.Add(new OrderEmail { Order = order, Recipient = email });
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
        var changed = await owned.Where(o => o.Status == "Pending" && o.TransactionNo == null)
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
