using Libero.API.Data;
using Libero.Shared.DTOs;
using Libero.Shared.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Controllers;

[ApiController]
[Route("api/carts")]
public class CartsController : ControllerBase
{
    private readonly AppDbContext _context;

    public CartsController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet("{userId:int}")]
    public async Task<ActionResult<List<CartItemDto>>> GetCart(int userId)
    {
        if (!await _context.Users.AnyAsync(user => user.Id == userId))
        {
            return NotFound(new { message = "Không tìm thấy tài khoản." });
        }

        var cartItems = await _context.Carts
            .Where(cart => cart.UserId == userId)
            .SelectMany(cart => cart.CartItems)
            .Include(item => item.Book)
            .Select(item => new { item.Quantity, item.Book })
            .ToListAsync();

        return Ok(cartItems.Select(item => new CartItemDto
            {
                Quantity = item.Quantity,
                Book = ToBookDto(item.Book)
            }).ToList());
    }

    [HttpPost("{userId:int}/items")]
    public async Task<IActionResult> AddItem(int userId, AddCartItemRequestDto request)
    {
        if (request.Quantity <= 0)
        {
            return BadRequest(new { message = "Số lượng phải lớn hơn 0." });
        }

        var userExists = await _context.Users.AnyAsync(user => user.Id == userId);
        if (!userExists)
        {
            return NotFound(new { message = "Không tìm thấy tài khoản." });
        }

        var book = await _context.Books
            .FirstOrDefaultAsync(candidate => candidate.Id == request.BookId && candidate.IsActive);
        if (book is null)
        {
            return NotFound(new { message = "Không tìm thấy sách." });
        }

        var cart = await _context.Carts
            .Include(existingCart => existingCart.CartItems)
            .FirstOrDefaultAsync(existingCart => existingCart.UserId == userId);
        if (cart is null)
        {
            cart = new Cart { UserId = userId };
            _context.Carts.Add(cart);
        }

        var cartItem = cart.CartItems.FirstOrDefault(item => item.BookId == book.Id);
        var newQuantity = (cartItem?.Quantity ?? 0) + request.Quantity;
        if (newQuantity > book.StockQuantity)
        {
            return BadRequest(new { message = "Số lượng vượt quá tồn kho." });
        }

        if (cartItem is null)
        {
            cart.CartItems.Add(new CartItem
            {
                BookId = book.Id,
                Quantity = request.Quantity
            });
        }
        else
        {
            cartItem.Quantity = newQuantity;
        }

        cart.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpPut("{userId:int}/items/{bookId:int}")]
    public async Task<IActionResult> UpdateItem(int userId, int bookId, UpdateCartItemRequestDto request)
    {
        if (request.Quantity <= 0)
        {
            return BadRequest(new { message = "Số lượng phải lớn hơn 0." });
        }

        var cart = await _context.Carts
            .Include(existingCart => existingCart.CartItems)
            .FirstOrDefaultAsync(existingCart => existingCart.UserId == userId);
        if (cart is null)
        {
            return NotFound(new { message = "Không tìm thấy giỏ hàng." });
        }

        var item = cart.CartItems.FirstOrDefault(cartItem => cartItem.BookId == bookId);
        if (item is null)
        {
            return NotFound(new { message = "Không tìm thấy sách trong giỏ hàng." });
        }

        var stockQuantity = await _context.Books
            .Where(book => book.Id == bookId && book.IsActive)
            .Select(book => (int?)book.StockQuantity)
            .FirstOrDefaultAsync();
        if (stockQuantity is null)
        {
            return NotFound(new { message = "Không tìm thấy sách." });
        }
        if (request.Quantity > stockQuantity.Value)
        {
            return BadRequest(new { message = "Số lượng vượt quá tồn kho." });
        }

        item.Quantity = request.Quantity;
        cart.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{userId:int}/items/{bookId:int}")]
    public async Task<IActionResult> RemoveItem(int userId, int bookId)
    {
        var cart = await _context.Carts
            .Include(existingCart => existingCart.CartItems)
            .FirstOrDefaultAsync(existingCart => existingCart.UserId == userId);
        if (cart is null)
        {
            return NoContent();
        }

        var item = cart.CartItems.FirstOrDefault(cartItem => cartItem.BookId == bookId);
        if (item is not null)
        {
            cart.CartItems.Remove(item);
            cart.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }

        return NoContent();
    }

    [HttpDelete("{userId:int}/items")]
    public async Task<IActionResult> ClearCart(int userId)
    {
        var cart = await _context.Carts
            .Include(existingCart => existingCart.CartItems)
            .FirstOrDefaultAsync(existingCart => existingCart.UserId == userId);
        if (cart is not null && cart.CartItems.Count > 0)
        {
            _context.CartItems.RemoveRange(cart.CartItems);
            cart.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }

        return NoContent();
    }

    private static BookDto ToBookDto(Book book) => new()
    {
        Id = book.Id,
        CategoryId = book.CategoryId,
        Title = book.Title,
        Author = book.Author,
        Publisher = book.Publisher ?? string.Empty,
        Price = book.Price,
        StockQuantity = book.StockQuantity,
        ImageUrl = book.ImageUrl,
        Description = book.Description,
        IsActive = book.IsActive,
        CreatedAt = book.CreatedAt
    };
}
