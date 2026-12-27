using System.Data;
using Libero.API.Data;
using Libero.Shared.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Controllers;

[Route("api/admin/members")]
public sealed class MembersController(AppDbContext db) : AdminController(db)
{
    [HttpGet]
    public Task<List<MemberRow>> Find(CancellationToken ct,string? q=null,int? before=null)
    {
        var query=Db.Users.AsNoTracking().Where(u=>u.Role.RoleName=="Customer" && (before==null || u.Id<before));
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term=q.Trim().ToLowerInvariant();
            int.TryParse(term,out var id);
            query=query.Where(u=>u.Id==id || u.Username.ToLower().Contains(term) ||
                EF.Functions.Unaccent(u.FullName.ToLower()).Contains(EF.Functions.Unaccent(term)) ||
                u.Phone!=null && u.Phone.Contains(term) || u.Email!=null && u.Email.ToLower().Contains(term));
        }
        return query.OrderByDescending(u=>u.Id).Take(50)
            .Select(u=>new MemberRow(u.Id,u.Username,u.FullName,u.Phone,u.Email,u.IsActive,u.AccessVersion)).ToListAsync(ct);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Edit(int id,MemberEdit input,CancellationToken ct)
    {
        await using var tx=await Db.Database.BeginTransactionAsync(ct);
        await Db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(803, 1)",ct);
        if (await Db.Users.AnyAsync(u=>u.Id!=id && (u.Username==input.Phone || u.Phone==input.Phone),ct))
            return Conflict("Số điện thoại đã sử dụng.");
        var changed=await Db.Users.Where(u=>u.Id==id && u.Role.RoleName=="Customer" && u.AccessVersion==input.Version &&
            u.FullName==input.PreviousName && u.Phone==input.PreviousPhone)
            .ExecuteUpdateAsync(s=>s.SetProperty(u=>u.FullName,input.Name.Trim()).SetProperty(u=>u.Phone,input.Phone),ct);
        if (changed!=1) return Conflict("Hồ sơ đã thay đổi. Hãy tải lại.");
        Audit($"Cập nhật thông tin liên hệ khách hàng #{id}");
        Db.Notify(id,"account","Hồ sơ được cập nhật","Nhà sách đã cập nhật thông tin liên hệ của bạn.");
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpGet("{id:int}/history")]
    public async Task<ActionResult<MemberHistory>> History(int id,CancellationToken ct,int? before=null)
    {
        await using var tx=await Db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);
        if (!await Db.Users.AnyAsync(u=>u.Id==id && u.Role.RoleName=="Customer",ct)) return NotFound();
        var orders=Db.Orders.Where(o=>o.CustomerId==id);
        var totals=await orders.Where(o=>o.Status=="Completed" && o.CaseState!="Refunded").GroupBy(o=>1)
            .Select(g=>new { Count=g.Count(), Paid=g.Sum(o=>o.TotalPrice-(o.CaseState=="PartialRefund"?o.RefundAmount:0)),
                Shipping=g.Sum(o=>o.ShippingFee) }).SingleOrDefaultAsync(ct);
        var rows=await orders.Where(o=>before==null || o.Id<before).OrderByDescending(o=>o.Id).Take(50)
            .Select(o=>new MemberPurchase(o.Id,o.OrderDate,o.PaymentMethod,o.Status,o.TotalPrice,
                o.CaseState=="Refunded"?o.TotalPrice:o.CaseState=="PartialRefund"?o.RefundAmount:0)).ToListAsync(ct);
        await tx.CommitAsync(ct);
        return new MemberHistory(totals?.Count??0,totals?.Paid??0,totals==null?0:
            (int)Math.Min(int.MaxValue,(totals.Paid-totals.Shipping)/10000),rows);
    }
}