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

    [HttpGet("search")]
    public async Task<ActionResult<CatalogPage>> Search(CancellationToken ct, string? q = null,
        int field = 0, int price = 0, int sort = 0, bool available = false, bool favorites = false,
        bool home = false, int page = 0)
    {
        if (page is < 0 or > 10000000 || q?.Length > 250) return BadRequest();
        var source = _context.Books.AsNoTracking().Where(b => b.IsActive);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var keyword = q.Trim().ToLowerInvariant();
            if (field is 0 or 5)
                source = source.Where(b => (field == 0 &&
                    EF.Functions.Unaccent((b.Title+" "+b.Author+" "+b.Publisher+" "+b.Category.CategoryName).ToLower())
                        .Contains(EF.Functions.Unaccent(keyword))) ||
                    b.Genres.Any(g => EF.Functions.Unaccent(g.Name.ToLower()).Contains(EF.Functions.Unaccent(keyword))));
            else source = source.Where(b => EF.Functions.Unaccent((field == 1 ? b.Title : field == 2 ?
                b.Author : field == 3 ? b.Publisher ?? "" : b.Category.CategoryName).ToLower())
                .Contains(EF.Functions.Unaccent(keyword)));
        }
        if (available) source = source.Where(b => b.StockQuantity > 0);
        if (favorites) source = source.Where(b => _context.Favorites.Any(f => f.UserId == Viewer && f.BookId == b.Id));
        source = price switch
        {
            1 => source.Where(b => b.Price < 100000),
            2 => source.Where(b => b.Price >= 100000 && b.Price <= 200000),
            3 => source.Where(b => b.Price > 200000),
            _ => source
        };
        var filtered = Project(source);
        if (sort == 1) filtered = filtered.Where(b => b.Sold > 0);
        var ordered = sort switch
        {
            1 => filtered.OrderByDescending(b => b.Sold).ThenByDescending(b => b.Id),
            2 => filtered.OrderBy(b => b.Price).ThenBy(b => b.Id),
            3 => filtered.OrderByDescending(b => b.Price).ThenBy(b => b.Id),
            4 => filtered.OrderBy(b => b.Title).ThenBy(b => b.Id),
            _ => filtered.OrderByDescending(b => b.CreatedAt).ThenByDescending(b => b.Id)
        };
        if (home && !favorites && string.IsNullOrWhiteSpace(q))
        {
            var top = await ordered.Take(10).ToListAsync(ct);
            return new CatalogPage(top.Count,top);
        }
        return new CatalogPage(await filtered.CountAsync(ct),await ordered.Skip(page*12).Take(12).ToListAsync(ct));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<BookDto>> GetBook(int id, CancellationToken ct)
    {
        var book = await Catalog.SingleOrDefaultAsync(b => b.Id == id, ct);
        return book == null ? NotFound() : book;
    }

    private int Viewer => int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
    private IQueryable<BookDto> Catalog => Project(_context.Books);
    private IQueryable<BookDto> Project(IQueryable<Libero.Shared.Models.Book> source) => source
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
