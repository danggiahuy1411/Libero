using Libero.Shared.DTOs;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Data;

internal static class Reconciliation
{
    // Run all comparisons within the caller's repeatable-read transaction.
    public static async Task<List<CheckLine>> Check(AppDbContext db,CancellationToken ct)
    {
        var issues=new List<CheckLine>();
        var balances=db.Books.Select(b=>new {
            b.Id,b.StockQuantity,
            Last=db.InventoryLogs.Where(l=>l.BookID==b.Id && l.Remaining!=null)
                .OrderByDescending(l=>l.Id).Select(l=>l.Remaining).FirstOrDefault()
        });
        issues.AddRange(await balances.Where(b=>b.Last!=null && b.Last!=b.StockQuantity)
            .Select(b=>new CheckLine("Tồn kho",b.Id,b.Last!.Value,b.StockQuantity)).ToListAsync(ct));

        var orders=db.Orders.Select(o=>new {o.Id,o.TotalPrice,
            Expected=o.OrderDetails.Sum(d=>d.Quantity*d.UnitPrice)-o.Discount+o.ShippingFee});
        issues.AddRange(await orders.Where(o=>o.Expected!=o.TotalPrice)
            .Select(o=>new CheckLine("Giá trị đơn",o.Id,o.Expected,o.TotalPrice)).ToListAsync(ct));

        var shifts=db.Shifts.Select(s=>new {s.Id,s.Sales,
            Expected=db.Orders.Where(o=>o.ShiftId==s.Id && o.PaymentMethod=="Cash").Sum(o=>o.TotalPrice)});
        issues.AddRange(await shifts.Where(s=>s.Sales!=s.Expected)
            .Select(s=>new CheckLine("Doanh số ca",s.Id,s.Expected,s.Sales)).ToListAsync(ct));

        issues.AddRange(await db.Shifts.Where(s=>s.Closed!=null && s.Counted!=null && s.Counted!=s.Opening+s.Sales)
            .Select(s=>new CheckLine("Lệch két",s.Id,s.Opening+s.Sales,s.Counted!.Value)).ToListAsync(ct));
        var payments=db.Receipts.Select(r=>new {r.Id,r.Total,Paid=db.Money.Where(m=>m.ReceiptId==r.Id).Sum(m=>m.Amount)});
        issues.AddRange(await payments.Where(p=>p.Paid>p.Total)
            .Select(p=>new CheckLine("Trả vượt phiếu",p.Id,p.Total,p.Paid)).ToListAsync(ct));
        return issues;
    }
}