using Libero.API.Data;
using Libero.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Libero.API;

public sealed class PaymentExpiry(IServiceScopeFactory scopes, ILogger<PaymentExpiry> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var expired = db.Orders.Where(o => o.PaymentMethod == "VNPAY" && o.Status == "Pending" &&
                    o.TransactionNo == null && o.OrderDate < DateTime.UtcNow.AddMinutes(-15));
                var orders = await expired.OrderBy(o => o.Id).Take(100).AsNoTracking().ToListAsync(ct);
                foreach (var order in orders)
                {
                    await using var tx = await db.Database.BeginTransactionAsync(ct);
                    // Recheck under the update lock in case an IPN or cancellation just committed.
                    if (await expired.Where(o => o.Id == order.Id)
                        .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, "Cancelled"), ct) == 0) continue;
                    if (!await db.Restore(order.Id, null, ct)) throw new InvalidOperationException("Cannot release stock");
                    db.OrderEvents.Add(new OrderEvent { ActorId = order.CustomerId!.Value, OrderId = order.Id,
                        Status = "Cancelled", Reason = "Hệ thống tự hủy do hết hạn thanh toán VNPAY." });
                    db.Notify(order.CustomerId!.Value,"order",$"Đã hủy đơn #{order.Id}","Đã hết hạn thanh toán VNPAY.");
                    await db.SaveChangesAsync(ct);
                    await tx.CommitAsync(ct);
                    db.ChangeTracker.Clear();
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                log.LogError(ex,"Failed to release unpaid orders");
            }
        }
    }
}