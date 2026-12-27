using System.Security.Claims;
using Libero.API.Data;
using Libero.Shared.DTOs;
using Libero.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Controllers;

[ApiController,Authorize(Roles="Staff,Admin"),Route("api/retail")]
public sealed class RetailController(AppDbContext db) : ControllerBase
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    [HttpGet("access")]
    public async Task<IActionResult> Access(CancellationToken ct) =>
        Ok(new Assignment(Actor,User.Identity!.Name ?? "",User.IsInRole("Admin") ? Capability.All :
            await db.Users.Where(u=>u.Id==Actor).Select(u=>u.Rights).SingleAsync(ct)));

    [HttpGet("restock"),StaffAccess(Capability.Inventory|Capability.Purchasing)]
    public async Task<List<Restock>> Suggestions(CancellationToken ct)
    {
        var since=DateTime.UtcNow.AddDays(-30);
        var sold=db.OrderDetails.Where(d=>d.Order.CaseState!="Refunded" &&
            db.OrderEvents.Any(e=>e.OrderId==d.OrderId && e.Status=="Completed" && e.CreatedAt>=since))
            .GroupBy(d=>d.BookId).Select(g=>new { Id=g.Key,Qty=g.Sum(d=>(long)d.Quantity -
                (d.Order.CaseState=="PartialRefund"?d.Requested:0)) });
        var query=from b in db.Books where b.IsActive
                  join s in sold on b.Id equals s.Id into sales
                  from s in sales.DefaultIfEmpty()
                  let count=(long?)s.Qty ?? 0
                  let need=5+(count*14+29)/30-b.StockQuantity
                  where need>0 || b.StockQuantity<=5
                  orderby need descending,b.Id
                  select new Restock(b.Id,b.Title,b.StockQuantity,count,need>0?need:1);
        return await query.Take(200).ToListAsync(ct);
    }

    [HttpPut("books/{id:int}/isbn"),StaffAccess(Capability.Catalog)]
    public async Task<IActionResult> Assign(int id,[FromBody]string code,CancellationToken ct)
    {
        var isbn=IsbnCode.Normalize(code);
        if (isbn==null) return BadRequest();
        var book=await db.Books.FindAsync([id],ct);
        if (book==null) return NotFound();
        book.Isbn=isbn;
        book.Revision=Guid.NewGuid();
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Conflict("ISBN đã gán hoặc sách đã thay đổi."); }
        return NoContent();
    }

    [HttpGet("export"),StaffAccess(Capability.Spreadsheet)]
    public Task<List<ImportRow>> Export(CancellationToken ct) => db.Books.AsNoTracking().OrderBy(b=>b.Id)
        .Select(b=>new ImportRow(b.Isbn ?? "",b.Title,b.Author,b.CategoryId,b.Price,b.StockQuantity,b.AverageCost ?? 0))
        .ToListAsync(ct);

    [HttpPost("import"),StaffAccess(Capability.Spreadsheet)]
    public async Task<ActionResult<ImportResult>> Import(ImportBatch batch,CancellationToken ct)
    {
        var errors=new List<string>();
        var ids=new HashSet<string>();
        var categories=await db.Categories.Select(c=>c.Id).ToListAsync(ct);
        var codes=batch.Rows.Select(row=>IsbnCode.Normalize(row?.Isbn)).ToArray();
        var existing=await db.Books.Where(b=>b.Isbn!=null && codes.Contains(b.Isbn)).Select(b=>b.Isbn).ToListAsync(ct);
        for (int i=0;i<batch.Rows.Count;i++)
        {
            var row=batch.Rows[i];
            var code=codes[i];
            string? error=code==null ? "ISBN sai" : !ids.Add(code) || existing.Contains(code) ? "ISBN trùng" :
                row==null || string.IsNullOrWhiteSpace(row.Title) || row.Title.Length>200 ||
                string.IsNullOrWhiteSpace(row.Author) || row.Author.Length>100 ? "Tên hoặc tác giả không hợp lệ" :
                !categories.Contains(row.CategoryId) ? "Không có danh mục" :
                row.Price is <=0 or >100000000 || !ShopRules.IsWholeVnd(row.Price) || row.Quantity is <0 or >100000 ||
                row.UnitCost is <0 or >100000000 || row.Quantity>0 && row.UnitCost==0 ||
                decimal.Round(row.UnitCost,4)!=row.UnitCost ? "Kiểm tra giá, số lượng và vốn" : null;
            if (error!=null) errors.Add($"Dòng {i+2}: {error}");
        }
        if (!batch.Commit || errors.Count>0) return new ImportResult(batch.Rows.Count-errors.Count,errors);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var books=batch.Rows.Select((r,i)=>new Book { Isbn=codes[i],Title=r.Title.Trim(),Author=r.Author.Trim(),
            CategoryId=r.CategoryId,Price=r.Price,AverageCost=r.UnitCost>0?r.UnitCost:null }).ToArray();
        db.AddRange(books);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Conflict("Danh mục đã thay đổi. Kiểm tra lại bảng tính."); }
        for (int i=0;i<books.Length;i++)
            if (batch.Rows[i].Quantity>0 && !db.Move(books[i],batch.Rows[i].Quantity,"Tồn đầu kỳ Excel",staffId:Actor))
                return Conflict("Không thể nhập tồn.");
        await db.WarnLowStock(ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new ImportResult(books.Length,[]);
    }
}