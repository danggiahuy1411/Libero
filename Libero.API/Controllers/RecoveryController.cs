using Libero.API.Data;
using Libero.Shared.DTOs;
using Libero.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Libero.API.Controllers;

[ApiController, Route("api/auth"), EnableRateLimiting("credentials")]
public sealed class RecoveryController(AppDbContext db, CustomerMail mail, IPasswordHasher<User> passwords) : ControllerBase
{
    private Task<User> Current()
    {
        var id = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return db.Users.SingleAsync(u => u.Id == id);
    }
    private const string Invalid = "Mã không đúng, đã hết hạn hoặc đã sử dụng.";

    [HttpGet("email")]
    public async Task<EmailState> State()
    {
        var account = await Current();
        return new(account.Email, account.VerifiedEmail != null);
    }

    [HttpPost("verify-email/request")]
    public async Task<IActionResult> RequestVerification()
    {
        if (!mail.Enabled) return StatusCode(503);
        var account = await Current();
        if (string.IsNullOrWhiteSpace(account.Email)) return Conflict("Lưu email trong hồ sơ trước khi xác minh.");
        return mail.Issue(account, false) ? Accepted() : StatusCode(503);
    }

    [HttpPost("verify-email")]
    public async Task<IActionResult> Verify(VerifyEmail input)
    {
        var user = await Current();
        if (!mail.Consume(user, false, input.Code)) return BadRequest(Invalid);
        user.VerifiedEmail = user.Email!.Trim().ToLowerInvariant();
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Conflict("Hồ sơ đã thay đổi. Hãy yêu cầu mã mới."); }
        catch (DbUpdateException e) when (e.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        { return Conflict("Email đã được xác minh cho tài khoản khác."); }
        return NoContent();
    }

    [AllowAnonymous, HttpPost("forgot-password")]
    public async Task<IActionResult> Forgot(EmailRequest input)
    {
        if (!mail.Enabled) return StatusCode(503);
        var address = input.Email.Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(u => u.IsActive && u.VerifiedEmail == address);
        if (user != null) mail.Issue(user, true);
        return Accepted();
    }

    [AllowAnonymous, HttpPost("reset-password")]
    public async Task<IActionResult> Reset(PasswordReset input)
    {
        var address = input.Email.Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(u => u.IsActive && u.VerifiedEmail == address);
        if (user == null || !mail.Consume(user, true, input.Code)) return BadRequest(Invalid);
        user.PasswordHash = passwords.HashPassword(user, input.Password);
        user.AccessVersion = Guid.NewGuid();
        db.Notify(user.Id, "account", "Đã đặt lại mật khẩu", "Các phiên đăng nhập cũ đã kết thúc.");
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Conflict("Tài khoản đã thay đổi. Hãy yêu cầu mã mới."); }
        return NoContent();
    }
}
