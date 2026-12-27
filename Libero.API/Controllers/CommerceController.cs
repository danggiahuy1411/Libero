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
        if (input.BookId != null && input.CategoryId != null ||
            input.BookId is int book && !await db.Books.AnyAsync(b => b.Id == book, ct) ||
            input.CategoryId is int category && !await db.Categories.AnyAsync(c => c.Id == category, ct))
            return BadRequest("Phạm vi ưu đãi không hợp lệ.");
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Promotions" ("Code","Percent","Minimum","Active","EndsUtc","BookId","CategoryId")
            VALUES ({input.Code},{input.Percent},{input.Minimum},{input.Active},{input.EndsUtc},{input.BookId},{input.CategoryId})
            ON CONFLICT ("Code") DO UPDATE SET "BookId"=excluded."BookId","CategoryId"=excluded."CategoryId","Percent"=excluded."Percent","Minimum"=excluded."Minimum",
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

    [StaffAccess(Capability.Orders)]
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
                (admin && o.TransactionNo != null ? "VNPAY " + o.TransactionNo + " · " + o.PaymentRef + " " : "") + o.Evidence, o.Coupon, o.Discount, o.ShippingFee)
            { Refund = o.RefundAmount > 0 ? o.RefundAmount : o.CaseState == "RefundDue" || o.CaseState == "Refunded" ? o.TotalPrice : 0 }).ToListAsync(ct);
    }

    [StaffAccess(Capability.Orders | Capability.Register)]
    [HttpGet("orders/{id:int}/bill")]
    public async Task<ActionResult<Bill>> Invoice(int id, CancellationToken ct)
    {
        var actor = Actor;
        bool own = User.IsInRole("Customer");
        var counterOnly=User.IsInRole("Staff") && !await db.Users.AnyAsync(u=>u.Id==actor &&
            (u.Rights & Capability.Orders)!=0,ct);
        var bill = await db.Orders.Where(o => o.Id == id && (!own || o.CustomerId == actor) && o.Status == "Completed" &&
            (!counterOnly || o.ProcessedByStaffId==actor && o.ShiftId!=null))
            .Select(o => new Bill(o.Id,o.OrderDate,o.ReceiverName ?? "",o.PaymentMethod,o.ShippingFee,o.Discount,
                o.TotalPrice,o.CaseState == "Refunded" ? o.TotalPrice : o.CaseState == "PartialRefund" ? o.RefundAmount : 0,
                o.OrderDetails.OrderBy(d => d.BookId).Select(d =>
                    new BillLine(d.BookId,d.BookTitle,d.Quantity,d.UnitPrice,d.AllocatedDiscount,d.Requested)).ToList())
                { CashTendered=o.CashTendered,ShiftId=o.ShiftId })
            .SingleOrDefaultAsync(ct);
        return bill == null ? NotFound() : bill;
    }

    [StaffAccess(Capability.Orders)]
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
                var purchased = await db.OrderDetails.Where(d => d.OrderId == id).ToListAsync(ct);
                var selected = input.Quantities ?? purchased.ToDictionary(d => d.BookId,d => d.Quantity);
                if (selected.Count == 0 || selected.Any(s => s.Value <= 0 ||
                    !purchased.Any(d => d.BookId == s.Key && d.Quantity >= s.Value))) return BadRequest();
                foreach (var line in purchased)
                {
                    line.Requested = selected.GetValueOrDefault(line.BookId);
                    line.RefundShare = decimal.Floor((line.UnitPrice*line.Quantity-line.AllocatedDiscount)*line.Requested/line.Quantity);
                }
                if (input.Action == "Return")
                    order.RefundAmount = purchased.All(d => d.Quantity == d.Requested) ? order.TotalPrice : purchased.Sum(d => d.RefundShare);
                if (input.Action == "Return" && order.RefundAmount <= 0)
                    return Conflict("Giá trị trả phải từ một đồng.");
                order.CaseState = input.Action;
                order.CaseReason = note;
                await db.NotifyRole("Staff","order",$"Đổi trả #{id}",note,ct);
                break;
            case ("Return" or "Exchange", "Reject"):
                order.RefundAmount = 0;
                order.CaseState = "Rejected";
                break;
            case ("Return" or "Exchange", "Good" or "Damaged"):
                var details = await db.OrderDetails.Where(d => d.OrderId == id).ToListAsync(ct);
                var lines = details.Where(d => d.Requested > 0).ToDictionary(d => d.BookId,d => d.Requested);
                if (lines.Count == 0) lines = details.ToDictionary(d => d.BookId,d => d.Quantity);
                order.Damaged = input.Action == "Damaged";
                var books = await db.LockBooks(lines.Keys.ToArray(), ct);
                if (books.Count != lines.Count) return Conflict("Thiếu đầu sách trong kho.");
                foreach (var book in books)
                {
                    var detail = details.Single(d => d.BookId == book.Id);
                    if (!order.Damaged) book.RestoreCost(detail.UnitCost,lines[book.Id]);
                    if (order.CaseState == "Exchange") detail.ReplacementCost = book.AverageCost;
                    if (input.Action == "Good" && !db.Move(book,lines[book.Id],"Nhận trả",id,Actor))
                        return Conflict("Không thể nhập kho.");
                    if (order.CaseState == "Exchange" && !db.Move(book,-lines[book.Id],"Xuất đổi",id,Actor))
                        return Conflict("Không đủ sách để đổi.");
                }
                order.CaseState = order.CaseState == "Exchange" ? "Exchanged" : "RefundDue";
                await db.WarnLowStock(ct);
                break;
            case ("RefundDue","Refund"):
                // Legacy whole-order claims and cancelled prepaid orders have no item-level request.
                if (order.RefundAmount == 0)
                {
                    if (await db.OrderDetails.AnyAsync(d => d.OrderId == id && d.Requested > 0,ct)) return Conflict();
                    order.RefundAmount = order.TotalPrice;
                }
                order.CaseState = order.RefundAmount == order.TotalPrice ? "Refunded" : "PartialRefund";
                break;
            default: return Conflict("Trạng thái không phù hợp. Vui lòng tải lại.");
        }
        if (!customer) order.Evidence += $" [{Actor} {DateTime.UtcNow:u} {input.Action}] {note}";
        if (order.CaseState == "RefundDue")
            await db.NotifyRole("Admin","order",$"Cần hoàn tiền #{id}",$"{order.RefundAmount:N0} đ",ct);
        if (order.CustomerId is int recipient) db.Notify(recipient,"order",$"Đổi trả #{id}",order.CaseState switch
        {
            "Rejected" => $"Từ chối: {note}", "RefundDue" => "Đã nhận sách, đang chờ hoàn tiền.",
            "Refunded" or "PartialRefund" => $"Đã ghi nhận hoàn {order.RefundAmount:N0} đ.", "Exchanged" => "Đã xuất sách đổi.",
            _ => "Đã gửi yêu cầu đến nhà sách."
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }
}
