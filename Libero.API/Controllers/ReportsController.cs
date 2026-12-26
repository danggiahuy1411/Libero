using System.Data;
using Libero.API.Data;
using Libero.Shared.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Controllers;

[Route("api/admin/reports")]
public sealed class ReportsController(AppDbContext db) : AdminController(db)
{
    // Vietnam calendar days. The upper bound is midnight after the last selected day.
    [HttpGet]
    public async Task<ActionResult<SalesReport>> Report([FromQuery] DateOnly from, [FromQuery] DateOnly to,
        CancellationToken ct)
    {
        int days = to.DayNumber - from.DayNumber + 1;
        if (days is < 1 or > 366 || from.Year < 2000 || to.Year >= 9999) return BadRequest();
        var start = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);
        var end = start.AddDays(days);
        var prior = start.AddDays(-days);

        await using var tx = await Db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var now = DateTime.UtcNow;
        var completions = Db.OrderEvents.Where(e => e.Status == "Completed" && e.Order.CaseState != "Refunded");
        var sales = completions.Where(e => e.CreatedAt >= start && e.CreatedAt < end);
        var previous = await completions.Where(e => e.CreatedAt >= prior && e.CreatedAt < start)
            .SumAsync(e => e.Order.TotalPrice - (e.Order.CaseState == "PartialRefund" ? e.Order.RefundAmount : 0), ct);
        var created = await Db.Orders.CountAsync(o => o.OrderDate >= start && o.OrderDate < end, ct);
        var cancelled = await Db.OrderEvents.CountAsync(e => e.Status == "Cancelled" &&
            e.CreatedAt >= start && e.CreatedAt < end, ct);

        var returned = await Db.OrderEvents.CountAsync(e => e.Status == "Returned" &&
            e.CreatedAt >= start && e.CreatedAt < end, ct);

        var daily = await sales.GroupBy(e => e.CreatedAt.AddHours(7).Date)
            .Select(g => new { Day = g.Key, Revenue = g.Sum(e => e.Order.TotalPrice - (e.Order.CaseState == "PartialRefund" ? e.Order.RefundAmount : 0)), Orders = g.Count() })
            .ToDictionaryAsync(x => DateOnly.FromDateTime(x.Day), ct);
        var trend = Enumerable.Range(0, days).Select(i =>
        {
            var day = from.AddDays(i);
            var totals = daily.GetValueOrDefault(day);
            return new SalesPoint(day, totals?.Revenue ?? 0, totals?.Orders ?? 0);
        }).ToList();

        var products = await Db.OrderDetails.Where(d => sales.Any(s => s.OrderId == d.OrderId))
            .GroupBy(d => d.BookId)
            .Select(g => new
            {
                Id = g.Key, Title = g.OrderByDescending(d => d.Id).First().BookTitle,
                Units = g.Sum(d => (long)d.Quantity - (d.Order.CaseState == "PartialRefund" ? d.Requested : 0)),
                Revenue = g.Sum(d => d.UnitPrice*d.Quantity - d.AllocatedDiscount - (d.Order.CaseState == "PartialRefund" ? d.RefundShare : 0))
            }).Where(x => x.Units > 0).OrderByDescending(x => x.Units).ThenByDescending(x => x.Revenue).ThenBy(x => x.Id)
            .Select(x => new ProductSales(x.Id, x.Title, x.Units, x.Revenue)).ToListAsync(ct);
        var staff = await sales.GroupBy(e => e.Actor.Username)
            .OrderByDescending(g => g.Sum(e => e.Order.TotalPrice - (e.Order.CaseState == "PartialRefund" ? e.Order.RefundAmount : 0)))
            .Select(g => new StaffSales(g.Key, g.Count(), g.Sum(e => e.Order.TotalPrice - (e.Order.CaseState == "PartialRefund" ? e.Order.RefundAmount : 0)))).ToListAsync(ct);

        var stock = await Db.Books.Where(b => b.IsActive).GroupBy(b => b.Category.CategoryName)
            .OrderBy(g => g.Key)
            .Select(g => new StockSummary(g.Key, g.Count(), g.Sum(b => (long)b.StockQuantity),
                g.Count(b => b.StockQuantity > 0 && b.StockQuantity <= 5), g.Count(b => b.StockQuantity == 0),
                g.Sum(b => b.Price * b.StockQuantity))).ToListAsync(ct);
        var roles = await Db.Users.GroupBy(u => u.Role.RoleName)
            .Select(g => new { Role = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Role, x => x.Count, ct);
        int locked = await Db.Users.CountAsync(u => !u.IsActive, ct);
        var recent = await Db.AdminActivities.OrderByDescending(a => a.Id).Take(12)
            .Select(a => new Activity(a.CreatedAt, a.Actor.Username, a.Action)).ToListAsync(ct);
        await tx.CommitAsync(ct);
        return new SalesReport(from, to, now, trend.Sum(d => d.Revenue), previous, trend.Sum(d => d.Sales),
            created, cancelled, roles.GetValueOrDefault("Customer"), roles.GetValueOrDefault("Staff"),
            roles.GetValueOrDefault("Admin"), locked, trend, products, staff, stock, recent, returned);
    }
}
