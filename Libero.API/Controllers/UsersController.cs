using System.Security.Claims;
using Libero.API.Data;
using Libero.Shared.DTOs;
using Libero.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Libero.API.Controllers;

[ApiController, Authorize(Roles = "Admin")]
public abstract class AdminController(AppDbContext db) : ControllerBase
{
    protected AppDbContext Db => db;
    protected int ActorId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    protected void Audit(string action) =>
        Db.AdminActivities.Add(new AdminActivity { ActorId = ActorId, Action = action });
}

[Route("api/users")]
public sealed class UsersController(AppDbContext db, IPasswordHasher<User> hasher) : AdminController(db)
{
    [HttpGet]
    public Task<List<AdminUser>> List(CancellationToken ct) =>
        Db.Users.OrderByDescending(u => u.Id)
            .Select(u => new AdminUser(u.Id, u.Username, u.FullName, u.Phone, u.Email,
                u.CreatedAt, u.Role.RoleName, u.IsActive, u.AccessVersion)).ToListAsync(ct);

    [HttpPost("staff")]
    public async Task<IActionResult> Create(CreateStaff data, CancellationToken ct)
    {
        var username = data.Username.Trim();
        await using var tx = await Db.Database.BeginTransactionAsync(ct);
        await Db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(803, 1)", ct);
        if (await Db.Users.AnyAsync(u => u.Username == username || u.Phone == username ||
            u.Username == data.Phone || u.Phone == data.Phone, ct))
            return Conflict("Tên đăng nhập hoặc điện thoại đã được sử dụng.");
        var user = new User
        {
            Username = username, FullName = data.FullName.Trim(), Phone = data.Phone,
            RoleId = await Db.Roles.Where(r => r.RoleName == "Staff").Select(r => r.Id).SingleAsync(ct),
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = hasher.HashPassword(user, data.Password);
        Db.Users.Add(user);
        Audit($"Tạo tài khoản nhân viên {username}");
        try { await Db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { return Conflict("Tên đăng nhập đã được sử dụng."); }
        await tx.CommitAsync(ct);
        return Ok(user.Id);
    }

    [HttpPut("{id:int}/access")]
    public async Task<IActionResult> Access(int id, ChangeAccess data, CancellationToken ct)
    {
        if (ActorId == id) return Conflict("Không thể tự đổi quyền hoặc khóa tài khoản đang sử dụng.");
        if (data.RoleName is not ("Admin" or "Staff" or "Customer")) return BadRequest();

        // Two administrators cannot simultaneously disable or demote each other.
        await using var tx = await Db.Database.BeginTransactionAsync(ct);
        await Db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(803, 2)", ct);
        if (!await Db.Users.AnyAsync(u => u.Id == ActorId && u.IsActive && u.Role.RoleName == "Admin", ct))
            return Forbid();
        var user = await Db.Users.Include(u => u.Role).SingleOrDefaultAsync(u => u.Id == id, ct);
        if (user == null) return NotFound();
        if (user.AccessVersion != data.AccessVersion) return Conflict("Quyền đã thay đổi. Hãy tải lại.");
        if (user.Role.RoleName == data.RoleName && user.IsActive == data.IsActive) return NoContent();

        await Db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(813,{id})",ct);
        if (await Db.Shifts.AnyAsync(s=>s.OperatorId==id && s.Closed==null,ct))
            return Conflict("Hãy chốt ca trước khi khóa hoặc đổi vai trò.");
        if (user.Role.RoleName != data.RoleName) user.Rights=Capability.Legacy;
        Audit($"{user.Username}: {user.Role.RoleName} → {data.RoleName}, {(data.IsActive ? "hoạt động" : "đã khóa")}");
        user.RoleId = await Db.Roles.Where(r => r.RoleName == data.RoleName).Select(r => r.Id).SingleAsync(ct);
        user.IsActive = data.IsActive;
        user.AccessVersion = Guid.NewGuid();
        Db.Notify(id, "account", "Quyền truy cập đã thay đổi", $"Vai trò hiện tại của bạn là {data.RoleName}.");
        await Db.NotifyRole("Admin", "account", "Thay đổi quyền truy cập",
            $"Đã cập nhật quyền của {user.Username}.", ct);
        await Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }
}
