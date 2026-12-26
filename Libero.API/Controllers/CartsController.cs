using Libero.Shared.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace Libero.API.Controllers;

// Older clients include an account ID. All reads and writes still use the session owner.
public sealed partial class CartController
{
    [HttpGet("~/api/carts/{userId:int}")]
    public async Task<IActionResult> GetCart(int userId, CancellationToken ct)
    {
        if (userId != CustomerId) return Forbid();
        var lines = await Get(ct);
        return Ok(lines.Select(line => new CartItemDto { Book = line.Book, Quantity = line.Quantity }));
    }

    [HttpPost("~/api/carts/{userId:int}/items")]
    public async Task<IActionResult> AddItem(int userId, AddCartItemRequestDto body, CancellationToken ct)
    {
        if (userId != CustomerId) return Forbid();
        return await Update(body.BookId, body.Quantity, true, ct);
    }

    [HttpPut("~/api/carts/{userId:int}/items/{bookId:int}")]
    public async Task<IActionResult> UpdateItem(int userId, int bookId, UpdateCartItemRequestDto body, CancellationToken ct)
    {
        if (userId != CustomerId) return Forbid();
        return await Update(bookId, body.Quantity, false, ct);
    }

    [HttpDelete("~/api/carts/{userId:int}/items")]
    [HttpDelete("~/api/carts/{userId:int}/items/{bookId:int}")]
    public async Task<IActionResult> RemoveItem(int userId, [FromRoute] int? bookId, CancellationToken ct)
    {
        if (userId != CustomerId) return Forbid();
        return await Remove(bookId, ct);
    }
}
