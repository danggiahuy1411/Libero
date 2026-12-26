using Libero.API.Data;
using Libero.Shared.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Controllers;

[Route("api/customer")]
public sealed class ReaderController(AppDbContext db) : CustomerController(db)
{
    [HttpPut("favorites/{id:int}")]
    public async Task<IActionResult> Save(int id, CancellationToken ct)
    {
        await using var tx = await LockCustomer(ct);
        if (!await Db.Books.AnyAsync(b => b.Id == id && b.IsActive, ct)) return NotFound();
        if (!await Db.Favorites.AnyAsync(f => f.BookId == id && f.UserId == CustomerId, ct))
        {
            Db.Favorites.Add(new Favorite { BookId = id, UserId = CustomerId });
            await Db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpDelete("favorites/{id:int}")]
    public async Task<IActionResult> Remove(int id, CancellationToken ct)
    {
        await using var tx = await LockCustomer(ct);
        await Db.Favorites.Where(f => f.UserId == CustomerId && f.BookId == id).ExecuteDeleteAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    private Task<bool> Eligible(int id, CancellationToken ct) =>
        Db.OrderDetails.AnyAsync(d => d.BookId == id && d.Order.CustomerId == CustomerId &&
            d.Order.Status == "Completed" && d.Order.CaseState != "Refunded" && (d.Order.CaseState != "PartialRefund" || d.Requested < d.Quantity) && !Db.Reviews.Any(r => r.UserId == CustomerId && r.BookId == id), ct);

    [HttpGet("books/{id:int}")]
    public async Task<ActionResult<BookExtras>> Details(int id, CancellationToken ct)
    {
        var book = await Db.Books.AsNoTracking().SingleOrDefaultAsync(b => b.Id == id && b.IsActive, ct);
        if (book == null) return NotFound();
        var related = await Db.Books.Where(b => b.IsActive && b.Id != id &&
                (b.CategoryId == book.CategoryId || b.Author == book.Author ||
                b.Genres.Any(g => g.Books.Any(other => other.Id == id))))
            .OrderByDescending(b => b.StockQuantity > 0).ThenByDescending(b => b.Author == book.Author)
            .ThenByDescending(b => b.Id).Take(4).Select(b => b.Id).ToListAsync(ct);
        var reviews = await Db.Reviews.Where(r => !r.Hidden && r.BookId == id).OrderByDescending(r => r.Id)
            .Take(50).Select(r => new ReaderReview(r.Stars, r.Comment, r.CreatedAt)).ToListAsync(ct);
        return new BookExtras(await Eligible(id, ct), reviews, related);
    }

    [HttpPost("books/{id:int}/reviews")]
    public async Task<IActionResult> Review(int id, ReviewInput input, CancellationToken ct)
    {
        await using var tx = await LockCustomer(ct);
        if (!await Db.Books.AnyAsync(b => b.Id == id && b.IsActive, ct)) return NotFound();
        if (!await Eligible(id, ct)) return Conflict("Chỉ đánh giá một lần sau khi nhận sách thành công.");
        Db.Reviews.Add(new BookReview { BookId = id, UserId = CustomerId, Stars = input.Stars, Comment = input.Comment.Trim() });
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    private IQueryable<DeliveryAddress> Mine => Db.Addresses.Where(a => a.UserId == CustomerId);

    [HttpGet("addresses")]
    public Task<List<SavedAddress>> Addresses(CancellationToken ct) => Mine.OrderByDescending(a => a.IsDefault)
        .ThenBy(a => a.Id).Select(a => new SavedAddress(a.Id, a.Receiver, a.Phone, a.Address, a.IsDefault)).ToListAsync(ct);

    [HttpPost("addresses")]
    [HttpPut("addresses/{id:int}")]
    public async Task<IActionResult> SaveAddress([FromRoute] int? id, AddressInput input, CancellationToken ct)
    {
        await using var tx = await LockCustomer(ct);
        var address = id == null ? new DeliveryAddress { UserId = CustomerId, Receiver = "", Phone = "", Address = "" }
            : await Mine.SingleOrDefaultAsync(a => a.Id == id, ct);
        if (address == null) return NotFound();
        if (input.IsDefault || !await Mine.AnyAsync(ct))
        {
            await Mine.Where(a => a.IsDefault && a.Id != address.Id).ExecuteUpdateAsync(s => s.SetProperty(a => a.IsDefault, false), ct);
            address.IsDefault = true;
        }
        address.Receiver = input.Receiver.Trim();
        address.Phone = input.Phone;
        address.Address = input.Address.Trim();
        if (id == null) Db.Addresses.Add(address);
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(address.Id);
    }

    [HttpDelete("addresses/{id:int}")]
    public async Task<IActionResult> DeleteAddress(int id, CancellationToken ct)
    {
        await using var tx = await LockCustomer(ct);
        if (await Mine.Where(a => a.Id == id).ExecuteDeleteAsync(ct) == 0) return NotFound();
        if (!await Mine.AnyAsync(a => a.IsDefault, ct))
            await Mine.OrderBy(a => a.Id).Take(1).ExecuteUpdateAsync(s => s.SetProperty(a => a.IsDefault, true), ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }
}
