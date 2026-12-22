using Libero.API.Data;
using Libero.Shared.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class BooksController : ControllerBase
{
    private readonly AppDbContext _context;

    public BooksController(AppDbContext context)
    {
        _context = context;
    }

    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Staff,Admin")]
    [HttpGet("inventory")]
    public async Task<IActionResult> Inventory(CancellationToken ct) =>
        Ok(await _context.Books.OrderBy(b => b.Id)
            .Select(b => new { b.Id, b.Title, b.StockQuantity, b.IsActive }).ToListAsync(ct));

    [HttpGet]
    public async Task<ActionResult<List<BookDto>>> GetAllBooks()
    {
        var books = await _context.Books
            .AsNoTracking()
            .Where(b => b.IsActive)
            .OrderByDescending(b => b.CreatedAt)
            .Select(b => new BookDto
            {
                Id = b.Id,
                CategoryId = b.CategoryId,
                Title = b.Title,
                Author = b.Author,
                Publisher = b.Publisher ?? string.Empty,
                Price = b.Price,
                StockQuantity = b.StockQuantity,
                ImageUrl = b.ImageUrl,
                Description = b.Description,
                IsActive = b.IsActive,
                CreatedAt = b.CreatedAt
            })
            .ToListAsync();

        return Ok(books);
    }
}
