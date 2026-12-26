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
    public Task<List<BookDto>> GetAllBooks(CancellationToken ct, int? before = null, int? limit = null)
    {
        if (limit == null) return Catalog.ToListAsync(ct);
        return Catalog.Where(b => before == null || b.Id < before).OrderByDescending(b => b.Id)
            .Take(Math.Clamp(limit.Value,1,250)).ToListAsync(ct);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<BookDto>> GetBook(int id, CancellationToken ct)
    {
        var book = await Catalog.SingleOrDefaultAsync(b => b.Id == id, ct);
        return book == null ? NotFound() : book;
    }

    private int Viewer => int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
    private IQueryable<BookDto> Catalog => _context.Books
            .AsNoTracking()
            .Where(b => b.IsActive)
            .OrderByDescending(b => b.CreatedAt).ThenByDescending(b => b.Id)
            .Select(b => new BookDto
            {
                Id = b.Id,
                IsFavorite = _context.Favorites.Any(f => f.UserId == Viewer && f.BookId == b.Id),
                Sold = _context.OrderDetails.Where(d => d.BookId == b.Id && d.Order.Status == "Completed" && d.Order.CaseState != "Refunded")
                    .Sum(d => (long)d.Quantity - (d.Order.CaseState == "PartialRefund" ? d.Requested : 0)),
                ReviewCount = _context.Reviews.Count(r => !r.Hidden && r.BookId == b.Id),
                Rating = _context.Reviews.Where(r => !r.Hidden && r.BookId == b.Id).Average(r => (double?)r.Stars) ?? 0,
                CategoryId = b.CategoryId,
                Category = b.Category.CategoryName,
                Genres = b.Genres.OrderBy(g => g.Name).Select(g => g.Name).ToArray(),
                Title = b.Title,
                Author = b.Author,
                Publisher = b.Publisher ?? string.Empty,
                Price = b.Price,
                StockQuantity = b.StockQuantity,
                ImageUrl = b.ImageUrl,
                Description = b.Description,
                IsActive = b.IsActive,
                CreatedAt = b.CreatedAt
            });
}
