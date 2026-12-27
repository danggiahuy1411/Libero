using System.Security.Claims;
using Libero.API.Data;
using Libero.Shared.DTOs;
using Libero.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Controllers;

[ApiController, Authorize(Roles = "Staff,Admin")]
[StaffAccess(Capability.Orders)]
[Route("api/staff/orders")]
public sealed class StaffOrdersController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public Task<List<StaffOrder>> List(CancellationToken ct) =>
        db.Orders.AsNoTracking().AsSplitQuery().OrderByDescending(o => o.Id)
            .Select(o => new StaffOrder(
                new Purchase(o.Id, o.OrderDate, o.Status, o.TotalPrice, o.ReceiverName, o.Phone,
                    o.ShippingAddress, o.Note, o.PaymentMethod,
                    o.OrderDetails.OrderBy(d => d.BookId).Select(d =>
                        new OrderLine(d.BookId, d.BookTitle, d.Quantity, d.UnitPrice)).ToList()) { Express = o.Express, PaidOnline = o.TransactionNo != null },
                o.Customer == null ? "Khách lẻ" : o.Customer.Username, o.ProcessedByStaff == null ? null : o.ProcessedByStaff.Username,
                db.OrderEvents.Where(e => e.OrderId == o.Id).OrderBy(e => e.Id)
                    .Select(e => new StatusEntry(e.CreatedAt, e.Actor.Username, e.Status, e.Reason, e.Id)).ToList()))
            .ToListAsync(ct);

    [HttpPost("{id:int}/status")]
    public async Task<IActionResult> Process(int id, Transition request, CancellationToken ct)
    {
        if ((request.From, request.To) is not (("Pending", "Confirmed" or "Cancelled") or
            ("Confirmed", "Shipping" or "Cancelled") or ("Shipping", "Completed" or "DeliveryFailed") or
            ("DeliveryFailed", "Shipping" or "Returning") or ("Returning", "Returned")))
            return BadRequest("Bước xử lý không hợp lệ.");
        if (request.To is "Cancelled" or "DeliveryFailed" && string.IsNullOrWhiteSpace(request.Reason))
            return BadRequest("Cần ghi rõ lý do.");
        if ((request.To == "Returned") != (request.Sellable != null))
            return BadRequest("Cần kiểm đếm sách khi nhận hoàn.");

        var staffId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var updated = await db.Orders.Where(o => o.Id == id && o.Status == request.From &&
            (request.To != "Confirmed" || o.PaymentMethod == "COD" || o.TransactionNo != null))
            .ExecuteUpdateAsync(set => set.SetProperty(o => o.Status, request.To)
                .SetProperty(o => o.ProcessedByStaffId, staffId), ct);
        if (updated == 0)
        {
            if (!await db.Orders.AnyAsync(o => o.Id == id, ct)) return NotFound();
            return Conflict("Đơn đã được xử lý. Hãy tải lại danh sách.");
        }

        // The conditional update holds the order lock. A second delivery attempt can
        // have the same status as the first but must not accept the old screen's action.
        var refundDue = request.To is "Cancelled" or "Returned" &&
            await db.Orders.Where(o => o.Id == id && o.TransactionNo != null)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.CaseState, "RefundDue"), ct) == 1;
        var events = db.OrderEvents.Where(e => e.OrderId == id);
        if (request.EventId is int expected
            ? await events.MaxAsync(e => (int?)e.Id, ct) != expected
            : await events.AnyAsync(e => e.Status == "DeliveryFailed", ct))
            return Conflict("Lịch sử giao hàng đã thay đổi. Hãy tải lại đơn.");

        if (request.Sellable is { } counts)
        {
            var details = await db.OrderDetails.Where(d => d.OrderId == id).ToDictionaryAsync(d => d.BookId,ct);
            var ordered = details.ToDictionary(p => p.Key,p => p.Value.Quantity);
            if (counts.Count != ordered.Count || ordered.Count == 0 ||
                ordered.Any(d => !counts.TryGetValue(d.Key, out int qty) || qty < 0 || qty > d.Value))
                return BadRequest("Số sách bán lại phải nằm trong số đã giao của từng đầu sách.");
            if (ordered.Any(d => counts[d.Key] != d.Value) && string.IsNullOrWhiteSpace(request.Reason))
                return BadRequest("Cần ghi rõ lý do loại sách khỏi kho bán.");

            var books = await db.LockBooks(ordered.Keys.ToArray(), ct);
            if (books.Count != ordered.Count) return Conflict("Thiếu sách trong kho.");
            foreach (var book in books)
            {
                int quantity = counts[book.Id];
                book.RestoreCost(details[book.Id].UnitCost,quantity);
                string note = $"Nhận hoàn: {quantity}/{ordered[book.Id]} cuốn bán lại được";
                if (quantity == 0)
                    db.InventoryLogs.Add(new InventoryLog { BookID = book.Id, OrderId = id, staffID = staffId,
                        ChangeQuantity = 0, Remaining = book.StockQuantity, CreatedAt = DateTime.UtcNow, Reason = note });
                else if (!db.Move(book, quantity, note, id, staffId))
                    return Conflict("Không thể hoàn kho.");
            }
        }
        if (request.To == "Cancelled" && !await db.Restore(id, staffId, ct))
            return Conflict("Không thể hoàn kho.");
        var recipient = await db.Orders.Where(o => o.Id == id).Select(o => o.CustomerId).SingleAsync(ct);
        var message = request.To switch
        {
            "Confirmed" => "Nhà sách đã xác nhận đơn hàng.",
            "Shipping" => "Sách đang được giao đến bạn.",
            "DeliveryFailed" => "Giao hàng chưa thành công. Nhà sách sẽ xử lý đơn của bạn.",
            "Returning" => "Đơn đang được chuyển về nhà sách.",
            "Returned" => "Nhà sách đã nhận lại đơn. Bạn không phải thanh toán.",
            "Completed" => "Giao hàng thành công và đã thanh toán.",
            _ => $"Đơn đã hủy. Lý do: {request.Reason?.Trim()}"
        };
        if (refundDue)
        {
            message += " Đơn VNPAY đang chờ hoàn tiền.";
            await db.NotifyRole("Admin", "order", $"Cần hoàn tiền #{id}", "Kiểm tra giao dịch VNPAY trong Dịch vụ.", ct);
        }
        if (recipient != null) db.Notify(recipient.Value, "order", $"Cập nhật đơn #{id}", message);
        db.OrderEvents.Add(new OrderEvent
        {
            OrderId = id, ActorId = staffId, Status = request.To, Reason = request.Reason?.Trim()
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }
}
