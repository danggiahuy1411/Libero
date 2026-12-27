using System.Security.Claims;
using Libero.API.Data;
using Libero.Shared.DTOs;
using Libero.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Controllers;

[ApiController, Route("api/register"), Authorize(Roles="Staff,Admin"), StaffAccess(Capability.Register)]
public sealed class RegisterController(AppDbContext db) : ControllerBase
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private Task Lock(int actor,CancellationToken ct) => db.Database.ExecuteSqlInterpolatedAsync(
        $"SELECT pg_advisory_xact_lock(813,{actor})",ct);
    private static bool Money(decimal amount) => amount is >= 0 and <= 999999999999 && ShopRules.IsWholeVnd(amount);

    [HttpGet("shifts")]
    public Task<List<TillShift>> History(CancellationToken ct)
    {
        var admin=User.IsInRole("Admin");
        return db.Shifts.Where(s => admin || s.OperatorId==Actor)
            .OrderBy(s => s.Closed!=null).ThenByDescending(s=>s.Id).Take(100).ToListAsync(ct);
    }

    [HttpPost("open")]
    public async Task<IActionResult> Open(ShiftCash cash,CancellationToken ct)
    {
        if (!Money(cash.Amount)) return BadRequest();
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await Lock(Actor,ct);
        if (!await db.Users.AnyAsync(u=>u.Id==Actor && u.IsActive &&
            (u.Role.RoleName=="Admin" || u.Role.RoleName=="Staff" && (u.Rights & Capability.Register)!=0),ct))
            return Forbid();
        if (await db.Shifts.AnyAsync(s=>s.OperatorId==Actor && s.Closed==null,ct)) return Conflict("Bạn đang có ca mở.");
        var shift=new TillShift { OperatorId=Actor, Opening=cash.Amount };
        db.Add(shift);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(shift);
    }

    [HttpPost("{id:int}/close")]
    public async Task<IActionResult> Close(int id,ShiftCash cash,CancellationToken ct)
    {
        if (!Money(cash.Amount)) return BadRequest();
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var owner=await db.Shifts.Where(s=>s.Id==id).Select(s=>(int?)s.OperatorId).SingleOrDefaultAsync(ct);
        if (owner==null || owner!=Actor && !User.IsInRole("Admin")) return NotFound();
        await Lock(owner.Value,ct);
        var shift=await db.Shifts.SingleAsync(s=>s.Id==id,ct);
        if (shift.Closed!=null) return Conflict("Ca đã chốt.");
        if (shift.Expected!=cash.Amount && string.IsNullOrWhiteSpace(cash.Note))
            return Conflict("Cần giải trình chênh lệch tiền mặt.");
        shift.Closed=DateTime.UtcNow;
        shift.Counted=cash.Amount;
        shift.Note=cash.Note?.Trim();
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(shift);
    }

    [HttpGet("{id:int}/sales")]
    public Task<List<SaleResult>> Sales(int id,CancellationToken ct)
    {
        var admin=User.IsInRole("Admin");
        return db.Orders.Where(o=>o.ShiftId==id && (admin || o.ProcessedByStaffId==Actor))
            .OrderByDescending(o=>o.Id).Select(o=>new SaleResult(o.Id,o.TotalPrice,(o.CashTendered ?? o.TotalPrice)-o.TotalPrice))
            .ToListAsync(ct);
    }

    [HttpGet("books")]
    public Task<List<CounterBook>> Books(string? q,CancellationToken ct)
    {
        var books=db.Books.Where(b=>b.IsActive);
        var isbn=IsbnCode.Normalize(q);
        if (isbn!=null) books=books.Where(b=>b.Isbn==isbn);
        else if (int.TryParse(q,out int id)) books=books.Where(b=>b.Id==id);
        else if (!string.IsNullOrWhiteSpace(q))
            books=books.Where(b=>EF.Functions.Unaccent(b.Title.ToLower()).Contains(EF.Functions.Unaccent(q.Trim().ToLower())));
        return books.OrderBy(b=>b.Id).Take(40).Select(b=>new CounterBook(b.Id,b.Isbn,b.Title,b.Price,b.StockQuantity)).ToListAsync(ct);
    }

    [HttpPost("member")]
    public async Task<ActionResult<MemberMatch>> Member([FromBody]string phone,CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(phone)) return BadRequest();
        var member=await db.Users.Where(u=>u.Phone==phone.Trim() && u.IsActive && u.Role.RoleName=="Customer")
            .Select(u=>new MemberMatch(u.Id,u.FullName)).SingleOrDefaultAsync(ct);
        return member==null ? Conflict("Không tìm thấy thành viên.") : member;
    }

    [HttpPost("sell")]
    public async Task<IActionResult> Sell(SaleRequest input,CancellationToken ct)
    {
        if (input.Token==Guid.Empty || !Money(input.Cash) || input.Items.Any(i=>i==null || i.Quantity is <1 or >100000) ||
            input.Items.DistinctBy(i=>i.BookId).Count()!=input.Items.Count) return BadRequest();
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await Lock(Actor,ct);
        // The unique sale token is shared by all registers, not scoped to a shift.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(815,{input.Token.GetHashCode()})",ct);
        var previous=await db.Orders.Include(o=>o.OrderDetails).SingleOrDefaultAsync(o=>o.CounterToken==input.Token,ct);
        if (previous!=null)
        {
            if (previous.ProcessedByStaffId!=Actor || previous.ShiftId!=input.ShiftId || previous.CashTendered!=input.Cash ||
                input.MemberId!=null && previous.CustomerId!=input.MemberId || previous.Phone!=(input.Phone?.Trim() ?? "") ||
                !previous.OrderDetails.OrderBy(d=>d.BookId).Select(d=>new QuoteLine(d.BookId,d.Quantity,d.UnitPrice))
                    .SequenceEqual(input.Items.OrderBy(i=>i.BookId))) return Conflict("Mã giao dịch đã dùng.");
            return Ok(new SaleResult(previous.Id,previous.TotalPrice,input.Cash-previous.TotalPrice));
        }
        var shift=await db.Shifts.SingleOrDefaultAsync(s=>s.Id==input.ShiftId && s.OperatorId==Actor && s.Closed==null,ct);
        if (shift==null) return Conflict("Cần mở ca bán hàng.");
        var phone=input.Phone?.Trim() ?? "";
        var buyer=phone=="" ? null : await db.Users.Where(u=>u.Phone==phone && u.IsActive && u.Role.RoleName=="Customer")
            .Select(u=>new { u.Id,u.FullName }).FirstOrDefaultAsync(ct);
        if (input.MemberId!=null && buyer?.Id!=input.MemberId) return Conflict("Thành viên đã thay đổi. Kiểm tra lại.");
        if (phone!="" && buyer==null) return Conflict("Không tìm thấy khách hàng. Để trống số điện thoại nếu bán lẻ.");
        var lines=input.Items.ToDictionary(i=>i.BookId);
        var books=await db.LockBooks(lines.Keys.ToArray(),ct);
        if (books.Count!=lines.Count || books.Any(b=>!b.IsActive || b.StockQuantity<lines[b.Id].Quantity ||
            b.Price!=lines[b.Id].UnitPrice || b.Price<=0 || !ShopRules.IsWholeVnd(b.Price)))
            return Conflict("Giá hoặc tồn kho thay đổi. Kiểm tra lại sách.");
        var total=books.Sum(b=>b.Price*lines[b.Id].Quantity);
        if (input.Cash<total || !Money(shift.Expected+total)) return Conflict("Số tiền nhận không đủ hoặc vượt giới hạn ca.");
        var order=new Order { CustomerId=buyer?.Id, ReceiverName=buyer?.FullName ?? "Khách lẻ", Phone=phone,
            ProcessedByStaffId=Actor, ShippingAddress="Nhận tại quầy", PaymentMethod="Cash", Status="Completed",
            CounterToken=input.Token, ShiftId=shift.Id, CashTendered=input.Cash, TotalPrice=total, OrderDate=DateTime.UtcNow,
            OrderDetails=books.Select(b=>new OrderDetail { BookId=b.Id,BookTitle=b.Title,Quantity=lines[b.Id].Quantity,
                UnitPrice=b.Price, UnitCost=b.AverageCost }).ToList() };
        shift.Sales+=total;
        db.Add(order);
        await db.SaveChangesAsync(ct);
        foreach (var b in books)
            if (!db.Move(b,-lines[b.Id].Quantity,"Bán tại quầy",order.Id,Actor)) return Conflict("Không đủ tồn kho.");
        db.OrderEvents.Add(new OrderEvent { OrderId=order.Id,ActorId=Actor,Status="Completed",Reason="Bán tại quầy" });
        if (buyer!=null) db.Notify(buyer.Id,"order",$"Đơn tại quầy #{order.Id}",$"Đã thu {total:N0} đ.");
        await db.WarnLowStock(ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(new SaleResult(order.Id,total,input.Cash-total));
    }
}