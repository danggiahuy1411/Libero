using System;
using System.Collections.Generic;
using System.Text;

namespace Libero.Shared.DTOs;
public class LoginResponseDto
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string? FullName { get; set; }
    public int RoleId { get; set; }       // 1: Customer, 2: Staff, 3: Admin
    public string RoleName { get; set; } = string.Empty;
}
