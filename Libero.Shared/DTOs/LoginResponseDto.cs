using System;
using System.Collections.Generic;
using System.Text;

namespace Libero.Shared.DTOs;
public class LoginResponseDto
{
    public required string AccessToken { get; set; }
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string? FullName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? IdentityCard { get; set; }
    public int RoleId { get; set; }       // 1: Customer, 2: Staff, 3: Admin
    public string RoleName { get; set; } = string.Empty;
}
