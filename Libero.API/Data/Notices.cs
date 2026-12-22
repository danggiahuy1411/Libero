using Libero.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Data;

internal static class Notices
{
    public static void Notify(this AppDbContext db, int recipient, string type, string title, string message) =>
        db.Notifications.Add(new Notification
        {
            UserId = recipient, Title = title, Message = message, Type = type, CreatedAt = DateTime.UtcNow
        });

    public static async Task NotifyRole(this AppDbContext db, string role, string type, string title,
        string message, CancellationToken ct)
    {
        var ids = await db.Users.Where(u => u.IsActive && u.Role.RoleName == role).Select(u => u.Id).ToListAsync(ct);
        foreach (var id in ids) db.Notify(id, type, title, message);
    }

    public static async Task WarnLowStock(this AppDbContext db, CancellationToken ct)
    {
        var warnings = db.InventoryLogs.Local.Where(m => m.ChangeQuantity < 0 &&
            (m.Remaining == 0 || (m.Remaining <= 5 && m.Remaining - m.ChangeQuantity > 5)))
            .Select(m => $"#{m.BookID} còn {m.Remaining} cuốn").ToList();
        if (warnings.Count == 0) return;
        var message = string.Join(" · ", warnings.Take(6));
        if (warnings.Count > 6) message += $" và {warnings.Count - 6} đầu sách khác";
        await db.NotifyRole("Staff", "stock", "Kiểm tra tồn kho", message, ct);
        await db.NotifyRole("Admin", "stock", "Kiểm tra tồn kho", message, ct);
    }
}
