using System.Data;
using System.Security.Claims;
using Libero.API.Data;
using Libero.Shared.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Controllers;

[ApiController,Route("api/finance"),Authorize(Roles="Admin")]
public sealed class FinanceController(AppDbContext db) : ControllerBase
{
    [HttpGet("staff")]
    public Task<List<Assignment>> Staff(CancellationToken ct) => db.Users.Where(u=>u.Role.RoleName=="Staff")
        .OrderBy(u=>u.Username).Select(u=>new Assignment(u.Id,u.Username,u.Rights)).ToListAsync(ct);

    [HttpPut("staff/{id:int}")]
    public async Task<IActionResult> Grant(int id,[FromBody] Capability rights,CancellationToken ct)
    {
        if ((rights & ~Capability.All)!=0) return BadRequest();
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(813,{id})",ct);
        if (!rights.HasFlag(Capability.Register) && await db.Shifts.AnyAsync(s=>s.OperatorId==id && s.Closed==null,ct))
            return Conflict("Hãy chốt ca trước khi thu hồi quyền thu ngân.");
        if (await db.Users.Where(u=>u.Id==id && u.Role.RoleName=="Staff")
            .ExecuteUpdateAsync(set=>set.SetProperty(u=>u.Rights,rights),ct)==0) return NotFound();
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpGet("debts")]
    public Task<List<Debt>> Debts(CancellationToken ct) => db.Receipts.OrderByDescending(r=>r.Id)
        .Select(r=>new Debt(r.Id,r.Number,r.SupplierName,r.Total,db.Money.Where(m=>m.ReceiptId==r.Id).Sum(m=>m.Amount)))
        .ToListAsync(ct);

    [HttpGet("entries")]
    public Task<List<MoneyEntry>> Entries(int? before,CancellationToken ct) => db.Money
        .Where(m=>before==null || m.Id<before).OrderByDescending(m=>m.Id).Take(100).ToListAsync(ct);

    [HttpPost("entries")]
    public async Task<IActionResult> Post(MoneyRequest input,CancellationToken ct)
    {
        if (input.Token==Guid.Empty || input.Amount is <=0 or >9999999999999999 || !ShopRules.IsWholeVnd(input.Amount)
            || input.Kind is not ("Income" or "Expense" or "Tax" or "Supplier") ||
            (input.Kind=="Supplier")!=(input.ReceiptId!=null)) return BadRequest();
        var actor=int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(814,{input.Token.GetHashCode()})",ct);
        var existing=await db.Money.SingleOrDefaultAsync(m=>m.Token==input.Token,ct);
        if (existing!=null)
            return existing.ActorId==actor && existing.Kind==input.Kind && existing.Amount==input.Amount &&
                existing.ReceiptId==input.ReceiptId && existing.Note==input.Note.Trim() ? Ok(existing.Id) : Conflict("Trùng mã giao dịch.");
        if (input.ReceiptId is int id)
        {
            var receipt=await db.Receipts.FromSqlInterpolated($"SELECT * FROM \"Receipts\" WHERE \"Id\"={id} FOR UPDATE")
                .SingleOrDefaultAsync(ct);
            if (receipt==null) return NotFound();
            var paid=await db.Money.Where(m=>m.ReceiptId==id).SumAsync(m=>m.Amount,ct);
            if (paid+input.Amount>receipt.Total) return Conflict("Vượt dư nợ của phiếu nhập.");
        }
        var entry=new MoneyEntry { ActorId=actor,Token=input.Token,Note=input.Note.Trim(),Kind=input.Kind,
            Amount=input.Amount,ReceiptId=input.ReceiptId };
        db.Add(entry);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(entry.Id);
    }

    [HttpGet("statement")]
    public async Task<ActionResult<IncomeStatement>> Statement(DateOnly from,DateOnly to,CancellationToken ct)
    {
        if (from.Year<2000 || to.Year>=9999 || from>to || to.DayNumber-from.DayNumber>365) return BadRequest();
        var start=from.ToDateTime(TimeOnly.MinValue,DateTimeKind.Utc).AddHours(-7);
        var end=start.AddDays(to.DayNumber-from.DayNumber+1);
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);
        var result=await Calculate(start,end,ct);
        await tx.CommitAsync(ct);
        return result;
    }

    [HttpGet("report")]
    public async Task<ActionResult<FinanceReport>> Report(DateOnly from,DateOnly to,CancellationToken ct)
    {
        if (from.Year<2000 || to.Year>=9999 || from>to || to.DayNumber-from.DayNumber>365) return BadRequest();
        var start=from.ToDateTime(TimeOnly.MinValue,DateTimeKind.Utc).AddHours(-7);
        var end=start.AddDays(to.DayNumber-from.DayNumber+1);
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);
        var at=DateTime.UtcNow;
        var statement=await Calculate(start,end,ct);
        var ledger=await db.Money.Where(m=>m.CreatedAt>=start && m.CreatedAt<end).OrderBy(m=>m.Id)
            .Select(m=>new LedgerLine(m.Id,m.CreatedAt,m.Kind,m.Amount,m.Note,m.ReceiptId)).ToListAsync(ct);
        var shifts=await db.Shifts.Where(s=>s.Opened>=start && s.Opened<end).OrderBy(s=>s.Id).ToListAsync(ct);
        var report=new FinanceReport(from,to,at,statement,ledger,await Debts(ct),shifts,await Reconciliation.Check(db,ct));
        await tx.CommitAsync(ct);
        return report;
    }

    private async Task<IncomeStatement> Calculate(DateTime start,DateTime end,CancellationToken ct)
    {
        var margin=await OperationsController.Gross(db,start,end,ct);
        var freight=await db.OrderEvents.Where(e=>e.Status=="Completed" && e.Order.CaseState!="Refunded" &&
            e.CreatedAt>=start && e.CreatedAt<end).SumAsync(e=>e.Order.ShippingFee,ct);
        var amounts=await db.Money.Where(m=>m.CreatedAt>=start && m.CreatedAt<end)
            .GroupBy(m=>m.Kind).Select(g=>new { g.Key,Total=g.Sum(m=>m.Amount) }).ToDictionaryAsync(x=>x.Key,x=>x.Total,ct);
        return new IncomeStatement(margin,freight,amounts.GetValueOrDefault("Income"),amounts.GetValueOrDefault("Expense"),
            amounts.GetValueOrDefault("Tax"),amounts.GetValueOrDefault("Supplier"));
    }
}