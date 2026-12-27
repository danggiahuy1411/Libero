using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Libero.API.Data;
using Libero.Shared.DTOs;
using Libero.Shared.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IPasswordHasher<User> _passwordHasher;

    private readonly Sessions _sessions;

    public AuthController(AppDbContext context, IPasswordHasher<User> passwordHasher, Sessions sessions)
    {
        _sessions = sessions;
        _context = context;
        _passwordHasher = passwordHasher;
    }

    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("credentials")]
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequestDto request)
    {
        var username = request.Username.Trim();
        var phone = request.Phone.Trim();
        await using var tx = await _context.Database.BeginTransactionAsync();
        await _context.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(803, 1)");

        if (await _context.Users.AnyAsync(user => user.Username == username || user.Phone == phone || user.Username == phone || user.Phone == username))
        {
            return Conflict(new { message = "Tên đăng nhập hoặc số điện thoại đã tồn tại." });
        }

        var customerRole = await _context.Roles
            .SingleOrDefaultAsync(role => role.RoleName == "Customer");
        if (customerRole is null)
        {
            return Problem("Vai trò Customer chưa được cấu hình.");
        }

        var user = new User
        {
            RoleId = customerRole.Id,
            Username = username,
            FullName = username,
            Phone = phone,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

        _context.Users.Add(user);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation })
        {
            return Conflict();
        }

        await tx.CommitAsync();
        return StatusCode(StatusCodes.Status201Created);
    }

    [HttpPost("logout")]
    public IActionResult Logout()
    {
        _sessions.Revoke((string)HttpContext.Items[typeof(Sessions)]!);
        return NoContent();
    }

    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("credentials")]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequestDto request)
    {
        var account = request.Account.Trim();

        var user = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Username == account || u.Phone == account);

        if (user is null || !user.IsActive)
        {
            return Unauthorized(new { message = "Tài khoản hoặc mật khẩu không đúng." });
        }

        var passwordVerificationResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (passwordVerificationResult == PasswordVerificationResult.Failed)
        {
            return Unauthorized(new { message = "Tài khoản hoặc mật khẩu không đúng." });
        }

        return Ok(new LoginResponseDto
        {
            AccessToken = _sessions.Create(user),
            UserId = user.Id,
            Username = user.Username,
            FullName = user.FullName,
            Phone = user.Phone,
            Email = user.Email,
            Address = user.Address,
            IdentityCard = user.IdentityCard,
            RoleId = user.RoleId,
            RoleName = user.Role?.RoleName ?? "Customer"
        });
    }

    [HttpPut("{userId:int}/profile")]
    public async Task<IActionResult> UpdateProfile(int userId, UpdateProfileRequestDto request)
    {
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) != userId.ToString()) return Forbid();
        var user = await _context.Users.FindAsync(userId);
        if (user is null)
        {
            return NotFound(new { message = "Không tìm thấy tài khoản." });
        }

        var verificationResult = _passwordHasher.VerifyHashedPassword(
            user, user.PasswordHash, request.CurrentPassword);
        if (verificationResult == PasswordVerificationResult.Failed)
        {
            return UnprocessableEntity(new { message = "Mật khẩu hiện tại không đúng." });
        }

        var phone = request.Phone.Trim();
        await using var tx = await _context.Database.BeginTransactionAsync();
        await _context.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(803, 1)");
        if (await _context.Users.AnyAsync(u => u.Id != userId && (u.Phone == phone || u.Username == phone)))
            return Conflict();

        user.FullName = request.FullName.Trim();
        user.Email = request.Email.Trim();
        if (user.VerifiedEmail != user.Email.ToLowerInvariant()) user.VerifiedEmail = null;
        user.Phone = request.Phone.Trim();
        user.Address = request.Address.Trim();
        user.IdentityCard = string.IsNullOrWhiteSpace(request.IdentityCard) ? null : request.IdentityCard.Trim();

        try { await _context.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Conflict(); }
        await tx.CommitAsync();
        return NoContent();
    }

    [HttpPut("{userId:int}/password")]
    public async Task<IActionResult> ChangePassword(int userId, ChangePasswordRequestDto request)
    {
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) != userId.ToString()) return Forbid();
        var user = await _context.Users.FindAsync(userId);
        if (user is null)
        {
            return NotFound(new { message = "Không tìm thấy tài khoản." });
        }

        var verificationResult = _passwordHasher.VerifyHashedPassword(
            user, user.PasswordHash, request.CurrentPassword);
        if (verificationResult == PasswordVerificationResult.Failed)
        {
            return UnprocessableEntity(new { message = "Mật khẩu hiện tại không đúng." });
        }

        user.PasswordHash = _passwordHasher.HashPassword(user, request.NewPassword);
        try { await _context.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Conflict(); }
        return NoContent();
    }
}
