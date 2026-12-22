using Libero.API.Data;
using Libero.Shared.DTOs;
using Libero.Shared.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Controllers;

[Route("api/admin/catalog")]
public sealed class AdminCatalogController(AppDbContext db) : AdminController(db)
{
    [HttpGet]
    public async Task<CatalogSetup> Get(CancellationToken ct) => new(
        await Db.Categories.OrderBy(c => c.CategoryName)
            .Select(c => new Taxon(c.Id, c.CategoryName, c.Books.Count)).ToListAsync(ct),
        await Db.Genres.OrderBy(g => g.Name)
            .Select(g => new Taxon(g.Id, g.Name, g.Books.Count)).ToListAsync(ct),
        await Db.Books.OrderBy(b => b.Title).Select(b => new ClassifiedBook(b.Id, b.Title,
            b.CategoryId, b.Genres.Select(g => g.Id).ToArray(), b.Revision)).ToListAsync(ct));

    [HttpPost("{kind}")]
    public Task<IActionResult> Add(string kind, TermEdit edit, CancellationToken ct) => Save(kind, null, edit, ct);

    [HttpPut("{kind}/{id:int}")]
    public Task<IActionResult> Rename(string kind, int id, TermEdit edit, CancellationToken ct) => Save(kind, id, edit, ct);

    [HttpDelete("{kind}/{id:int}")]
    public Task<IActionResult> Delete(string kind, int id, [FromQuery] string name, CancellationToken ct) =>
        Save(kind, id, null, ct, name);

    private async Task<IActionResult> Save(string kind, int? id, TermEdit? edit, CancellationToken ct, string? original = null)
    {
        if (kind is not ("categories" or "genres")) return BadRequest();
        bool category = kind == "categories";
        var name = edit?.Name.Trim();
        if (category && name?.Length > 50) return BadRequest();
        await using var tx = await Db.Database.BeginTransactionAsync(ct);
        await Db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(803, 3)", ct);
        var label = category ? "danh mục" : "thể loại";
        if (name != null)
        {
            var duplicate = category
                ? await Db.Categories.AnyAsync(c => c.Id != id && c.CategoryName.ToLower() == name.ToLower(), ct)
                : await Db.Genres.AnyAsync(g => g.Id != id && g.Name.ToLower() == name.ToLower(), ct);
            if (duplicate) return Conflict("Tên đã tồn tại.");
        }

        if (id == null)
        {
            if (category) Db.Categories.Add(new Category { CategoryName = name! });
            else Db.Genres.Add(new Genre { Name = name! });
            Audit($"Thêm {label} {name}");
        }
        else
        {
            var c = category ? await Db.Categories.FromSqlInterpolated(
                $"SELECT * FROM \"Categories\" WHERE \"Id\" = {id} FOR UPDATE").SingleOrDefaultAsync(ct) : null;
            var g = category ? null : await Db.Genres.FromSqlInterpolated(
                $"SELECT * FROM \"Genres\" WHERE \"Id\" = {id} FOR UPDATE").SingleOrDefaultAsync(ct);
            var previous = c?.CategoryName ?? g?.Name;
            if (previous == null) return NotFound();
            if (previous != (edit?.PreviousName ?? original)) return Conflict("Tên đã thay đổi. Hãy tải lại.");

            if (edit == null)
            {
                if (await Db.Books.AnyAsync(b => category ? b.CategoryId == id : b.Genres.Any(x => x.Id == id), ct))
                    return Conflict("Còn sách đang sử dụng. Hãy chuyển sách trước khi xóa.");
                if (c != null)
                {
                    if (await Db.Categories.CountAsync(ct) == 1) return Conflict("Cần ít nhất một danh mục.");
                    Db.Categories.Remove(c);
                }
                else Db.Genres.Remove(g!);
                Audit($"Xóa {label} {previous}");
            }
            else
            {
                if (c != null) c.CategoryName = name!;
                else g!.Name = name!;
                Audit($"Đổi {label} {previous} → {name}");
            }
        }
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpPut("books/{id:int}/classification")]
    public async Task<IActionResult> Classify(int id, Classification data, CancellationToken ct)
    {
        await using var tx = await Db.Database.BeginTransactionAsync(ct);
        await Db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(803, 3)", ct);
        var book = await Db.Books.Include(b => b.Genres).SingleOrDefaultAsync(b => b.Id == id, ct);
        if (book == null) return NotFound();
        if (book.Revision != data.Revision) return Conflict("Sách đã thay đổi. Hãy tải lại.");
        if (!await Db.Categories.AnyAsync(c => c.Id == data.CategoryId, ct)) return BadRequest();
        var genres = await Db.Genres.Where(g => data.GenreIds.Contains(g.Id)).ToListAsync(ct);
        if (genres.Count != data.GenreIds.Length) return BadRequest();
        book.CategoryId = data.CategoryId;
        book.Genres = genres;
        book.Revision = Guid.NewGuid();
        Audit($"Phân loại sách #{id} · {book.Title}");
        try { await Db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Conflict("Sách đã thay đổi. Hãy tải lại."); }
        await tx.CommitAsync(ct);
        return NoContent();
    }
}
