using System.Security.Claims;
using Libero.API.Data;
using Libero.Shared.DTOs;
using Libero.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Libero.API.Controllers;

[Authorize(Roles = "Customer")]
[ApiController]
public abstract class CustomerController(AppDbContext db) : ControllerBase
{
    protected AppDbContext Db => db;
    protected int CustomerId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // Serialize this customer's cart edits and checkout, including creation of the first cart.
    protected async Task<IDbContextTransaction> LockCustomer(CancellationToken ct)
    {
        var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(802, {CustomerId})", ct);
        return tx;
    }

    protected IQueryable<CartItem> MyItems => Db.CartItems.Where(i => i.Cart.UserId == CustomerId);
}

[Route("api/cart")]
public sealed partial class CartController(AppDbContext db) : CustomerController(db)
{
    [HttpGet]
    public async Task<List<CartLine>> Get(CancellationToken ct) =>
        await MyItems.AsNoTracking().OrderBy(i => i.Id)
            .Select(i => new CartLine(new BookDto
            {
                Id = i.BookId, Title = i.Book.Title, Author = i.Book.Author,
                StockQuantity = i.Book.StockQuantity, ImageUrl = i.Book.ImageUrl,
                Price = i.Book.Price, IsActive = i.Book.IsActive
            }, i.Quantity)).ToListAsync(ct);

    [HttpPost("{bookId:int}")]
    public Task<IActionResult> Add(int bookId, QuantityRequest body, CancellationToken ct) =>
        Update(bookId, body.Quantity, true, ct);

    [HttpPut("{bookId:int}")]
    public Task<IActionResult> Set(int bookId, QuantityRequest body, CancellationToken ct) =>
        Update(bookId, body.Quantity, false, ct);

    private async Task<IActionResult> Update(int bookId, int quantity, bool add, CancellationToken ct)
    {
        await using var tx = await LockCustomer(ct);
        var book = await Db.Books.SingleOrDefaultAsync(b => b.Id == bookId && b.IsActive, ct);
        if (book == null) return NotFound();
        var cart = await Db.Carts.Include(c => c.CartItems)
            .SingleOrDefaultAsync(c => c.UserId == CustomerId, ct);
        var item = cart?.CartItems.SingleOrDefault(i => i.BookId == bookId);
        if (!add && item == null) return NotFound();
        long desired = add ? (long)quantity + (item?.Quantity ?? 0) : quantity;
        if (desired > book.StockQuantity) return Conflict("Không đủ sách trong kho.");
        if (cart == null)
        {
            cart = new Cart { UserId = CustomerId };
            Db.Carts.Add(cart);
        }
        cart.UpdatedAt = DateTime.UtcNow;
        if (item == null) cart.CartItems.Add(new CartItem { BookId = bookId, Quantity = quantity });
        else item.Quantity = (int)desired;
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpDelete]
    [HttpDelete("{bookId:int}")]
    public async Task<IActionResult> Remove([FromRoute] int? bookId, CancellationToken ct)
    {
        await using var tx = await LockCustomer(ct);
        var items = MyItems;
        if (bookId.HasValue) items = items.Where(i => i.BookId == bookId.Value);
        await items.ExecuteDeleteAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }
}
