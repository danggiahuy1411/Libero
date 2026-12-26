using System.Security.Claims;
using Libero.API.Data;
using Libero.Shared.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Controllers;

[ApiController, Authorize, Route("api/notifications")]
public sealed class NotificationsController(AppDbContext db) : ControllerBase
{
    private int Recipient => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<Inbox> Get(CancellationToken ct, [FromQuery] int? before = null)
    {
        var mine = db.Notifications.Where(n => n.UserId == Recipient);
        var items = await mine.Where(n => before == null || n.Id < before).OrderByDescending(n => n.Id).Take(51)
            .Select(n => new Notice(n.Id, n.Title, n.Message, n.Type, n.IsRead, n.CreatedAt)).ToListAsync(ct);
        return new Inbox(await mine.CountAsync(n => !n.IsRead, ct), items.Take(50).ToList(), items.Count > 50);
    }

    [HttpPut("{id:int}/read")]
    public async Task<IActionResult> Read(int id, CancellationToken ct)
    {
        var count = await db.Notifications.Where(n => n.UserId == Recipient && n.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(n => n.IsRead, true), ct);
        return count == 0 ? NotFound() : NoContent();
    }

    [HttpPut("read-through/{id:int}")]
    public async Task<IActionResult> ReadThrough(int id, CancellationToken ct)
    {
        await db.Notifications.Where(n => n.UserId == Recipient && !n.IsRead && n.Id <= id)
            .ExecuteUpdateAsync(update => update.SetProperty(n => n.IsRead, true), ct);
        return NoContent();
    }
}
