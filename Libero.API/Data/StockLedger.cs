using Libero.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Data;

internal static class StockLedger
{
    // Checkout, manual adjustments and returns all acquire row locks in the same order.
    public static Task<List<Book>> LockBooks(this AppDbContext db, int[] ids, CancellationToken ct) =>
        db.Books.FromSqlInterpolated($"""
            SELECT * FROM "Books" WHERE "Id" = ANY({ids}) ORDER BY "Id" FOR UPDATE
            """).ToListAsync(ct);

    public static bool Move(this AppDbContext db, Book book, int delta, string reason,
        int? orderId = null, int? staffId = null)
    {
        long next = (long)book.StockQuantity + delta;
        if (delta == 0 || next is < 0 or > int.MaxValue) return false;
        book.StockQuantity = (int)next;
        book.Revision = Guid.NewGuid();
        db.InventoryLogs.Add(new InventoryLog
        {
            BookID = book.Id, OrderId = orderId, ChangeQuantity = delta, Remaining = (int)next,
            Reason = reason, CreatedAt = DateTime.UtcNow, staffID = staffId
        });
        return true;
    }

    public static void RestoreCost(this Book book, decimal? unitCost, int count)
    {
        if (count <= 0 || unitCost == null || (book.StockQuantity > 0 && book.AverageCost == null)) return;
        book.AverageCost = decimal.Round(((book.AverageCost ?? 0)*book.StockQuantity + unitCost.Value*count) /
            ((long)book.StockQuantity + count),4);
    }

    public static async Task<bool> Restore(this AppDbContext db, int orderId, int? staffId, CancellationToken ct)
    {
        var quantities = await db.OrderDetails.Where(d => d.OrderId == orderId)
            .ToDictionaryAsync(d => d.BookId, ct);
        var books = await db.LockBooks(quantities.Keys.ToArray(), ct);
        foreach (var book in books)
        {
            var detail = quantities[book.Id];
            book.RestoreCost(detail.UnitCost,detail.Quantity);
            if (!db.Move(book,detail.Quantity,"Hủy đơn",orderId,staffId)) return false;
        }
        return books.Count == quantities.Count;
    }
}
