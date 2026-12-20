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

    public AuthController(AppDbContext context, IPasswordHasher<User> passwordHasher)
    {
        _context = context;
        _passwordHasher = passwordHasher;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequestDto request)
    {
        var username = request.Username.Trim();
        var phone = request.Phone.Trim();

        if (await _context.Users.AnyAsync(user => user.Username == username))
        {
            return Conflict(new { message = "Tên đăng nhập đã tồn tại." });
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
        await _context.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created);
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequestDto request)
    {
        var account = request.Account.Trim();

        var user = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Username == account || u.Phone == account);

        if (user is null)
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
            UserId = user.Id,
            Username = user.Username,
            FullName = user.FullName,
            RoleId = user.RoleId,
            RoleName = user.Role?.RoleName ?? "Customer"
        });
    }
}
