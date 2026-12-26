using System.Security.Claims;
using Libero.API.Data;
using Libero.Shared.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Controllers;

[ApiController, Authorize, Route("api/commerce")]
public sealed class CommerceController(AppDbContext db) : ControllerBase
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("offers")]
    public Task<List<Promotion>> Offers(CancellationToken ct)
    {
        var admin = User.IsInRole("Admin");
        return db.Promotions.Where(p => admin || (p.Active && p.EndsUtc > DateTime.UtcNow))
            .OrderBy(p => p.EndsUtc).ToListAsync(ct);
    }

    [HttpPut("offers"), Authorize(Roles="Admin")]
    public async Task<IActionResult> Save(Promotion input, CancellationToken ct)
    {
        if (input.EndsUtc.Kind != DateTimeKind.Utc || input.Active && input.EndsUtc <= DateTime.UtcNow)
            return BadRequest("Hạn dùng phải trong tương lai.");
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Promotions" ("Code","Percent","Minimum","Active","EndsUtc")
            VALUES ({input.Code},{input.Percent},{input.Minimum},{input.Active},{input.EndsUtc})
            ON CONFLICT ("Code") DO UPDATE SET "Percent"=excluded."Percent","Minimum"=excluded."Minimum",
                "Active"=excluded."Active","EndsUtc"=excluded."EndsUtc"
            """, ct);
        return NoContent();
    }

    [HttpGet("reviews"), Authorize(Roles="Admin")]
    public Task<List<Moderation>> Reviews(CancellationToken ct) =>
        db.Reviews.OrderByDescending(r => r.Id).Select(r =>
            new Moderation(r.Id, r.Book.Title, r.Stars, r.Comment, r.Hidden)).ToListAsync(ct);

    [HttpPut("reviews/{id:int}/{hidden:bool}"), Authorize(Roles="Admin")]
    public async Task<IActionResult> Moderate(int id, bool hidden, CancellationToken ct)
    {
        var changed = await db.Reviews.Where(r => r.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Hidden, hidden), ct);
        return changed == 0 ? NotFound() : NoContent();
    }

    [HttpGet("orders")]
    public async Task<List<ServiceCase>> Cases(CancellationToken ct)
    {
        bool customer = User.IsInRole("Customer");
        int actor = Actor;
        bool admin = User.IsInRole("Admin");
        return await db.Orders.Where(o => customer ? o.CustomerId == actor : o.CaseState != null)
            .OrderByDescending(o => o.Id).Select(o => new ServiceCase(o.Id, o.Status, o.TotalPrice,
                (o.Express ? "Nhanh · " : "Chuẩn · ") + (o.PaymentMethod == "COD" ? "COD" :
                o.TransactionNo == null ? "VNPAY chưa thu" : "VNPAY đã thu"),
                o.CaseState ?? "", o.CaseReason, customer ? null :
                (admin && o.TransactionNo != null ? "VNPAY " + o.TransactionNo + " · " + o.PaymentRef + " " : "") + o.Evidence, o.Coupon, o.Discount, o.ShippingFee)).ToListAsync(ct);
    }

    [HttpPost("orders/{id:int}")]
    public async Task<IActionResult> Process(int id, CaseAction input, CancellationToken ct)
    {
        bool customer = User.IsInRole("Customer");
        if (customer != (input.Action is "Return" or "Exchange") ||
            input.Action == "Refund" && !User.IsInRole("Admin")) return Forbid();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var order = await db.Orders.FromSqlInterpolated($"SELECT * FROM \"Orders\" WHERE \"Id\"={id} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        if (order == null || customer && order.CustomerId != Actor) return NotFound();
        var note = input.Note.Trim();
        switch (order.CaseState, input.Action)
        {
            case (null, "Return" or "Exchange") when order.Status == "Completed":
                if (!await db.OrderEvents.AnyAsync(e => e.OrderId == id && e.Status == "Completed" &&
                    e.CreatedAt >= DateTime.UtcNow.AddDays(-7), ct)) return Conflict("Đã hết hạn 7 ngày.");
                order.CaseState = input.Action;
                order.CaseReason = note;
                await db.NotifyRole("Staff","order",$"Đổi trả #{id}",note,ct);
                break;
            case ("Return" or "Exchange", "Reject"):
                order.CaseState = "Rejected";
                break;
            case ("Return" or "Exchange", "Good" or "Damaged"):
                var lines = await db.OrderDetails.Where(d => d.OrderId == id).ToDictionaryAsync(d => d.BookId,d => d.Quantity,ct);
                var books = await db.LockBooks(lines.Keys.ToArray(), ct);
                if (books.Count != lines.Count) return Conflict("Thiếu đầu sách trong kho.");
                foreach (var book in books)
                {
                    if (input.Action == "Good" && !db.Move(book,lines[book.Id],"Nhận trả",id,Actor))
                        return Conflict("Không thể nhập kho.");
                    if (order.CaseState == "Exchange" && !db.Move(book,-lines[book.Id],"Xuất đổi",id,Actor))
                        return Conflict("Không đủ sách để đổi.");
                }
                order.CaseState = order.CaseState == "Exchange" ? "Exchanged" : "RefundDue";
                await db.WarnLowStock(ct);
                break;
            case ("RefundDue","Refund"):
                order.CaseState = "Refunded";
                break;
            default: return Conflict("Trạng thái không phù hợp. Vui lòng tải lại.");
        }
        if (!customer) order.Evidence += $" [{Actor} {DateTime.UtcNow:u} {input.Action}] {note}";
        if (order.CaseState == "RefundDue")
            await db.NotifyRole("Admin","order",$"Cần hoàn tiền #{id}",$"{order.TotalPrice:N0} đ",ct);
        db.Notify(order.CustomerId,"order",$"Đổi trả #{id}",order.CaseState switch
        {
            "Rejected" => $"Từ chối: {note}", "RefundDue" => "Đã nhận sách, đang chờ hoàn tiền.",
            "Refunded" => $"Đã ghi nhận hoàn {order.TotalPrice:N0} đ.", "Exchanged" => "Đã xuất sách đổi.",
            _ => "Đã gửi yêu cầu đến nhà sách."
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }
}
