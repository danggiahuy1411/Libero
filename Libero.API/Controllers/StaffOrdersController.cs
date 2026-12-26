using System.Security.Claims;
using Libero.API.Data;
using Libero.Shared.DTOs;
using Libero.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Controllers;

[ApiController, Authorize(Roles = "Staff,Admin")]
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
                        new OrderLine(d.BookId, d.BookTitle, d.Quantity, d.UnitPrice)).ToList()),
                o.Customer.Username, o.ProcessedByStaff == null ? null : o.ProcessedByStaff.Username,
                db.OrderEvents.Where(e => e.OrderId == o.Id).OrderBy(e => e.Id)
                    .Select(e => new StatusEntry(e.CreatedAt, e.Actor.Username, e.Status, e.Reason)).ToList()))
            .ToListAsync(ct);

    [HttpPost("{id:int}/status")]
    public async Task<IActionResult> Process(int id, Transition request, CancellationToken ct)
    {
        if ((request.From, request.To) is not (("Pending", "Confirmed" or "Cancelled") or
            ("Confirmed", "Shipping" or "Cancelled") or ("Shipping", "Completed")))
            return BadRequest("Bước xử lý không hợp lệ.");
        if (request.To == "Cancelled" && string.IsNullOrWhiteSpace(request.Reason))
            return BadRequest("Cần lý do hủy.");

        var staffId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var updated = await db.Orders.Where(o => o.Id == id && o.Status == request.From)
            .ExecuteUpdateAsync(set => set.SetProperty(o => o.Status, request.To)
                .SetProperty(o => o.ProcessedByStaffId, staffId), ct);
        if (updated == 0)
        {
            if (!await db.Orders.AnyAsync(o => o.Id == id, ct)) return NotFound();
            return Conflict("Đơn đã được xử lý. Hãy tải lại danh sách.");
        }

        if (request.To == "Cancelled" && !await db.Restore(id, staffId, ct))
            return Conflict("Không thể hoàn kho.");
        var recipient = await db.Orders.Where(o => o.Id == id).Select(o => o.CustomerId).SingleAsync(ct);
        var message = request.To switch
        {
            "Confirmed" => "Nhà sách đã xác nhận đơn hàng.",
            "Shipping" => "Sách đang được giao đến bạn.",
            "Completed" => "Giao hàng thành công và đã thu tiền COD.",
            _ => $"Đơn đã hủy. Lý do: {request.Reason?.Trim()}"
        };
        db.Notify(recipient, "order", $"Cập nhật đơn #{id}", message);
        db.OrderEvents.Add(new OrderEvent
        {
            OrderId = id, ActorId = staffId, Status = request.To, Reason = request.Reason?.Trim()
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }
}
