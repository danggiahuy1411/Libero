using System.ComponentModel.DataAnnotations;

namespace Libero.Shared.DTOs;

public class LoginRequestDto
{
    [Required(ErrorMessage = "Vui lòng nhập tên đăng nhập hoặc số điện thoại.")]
    [MaxLength(50)]
    public string Account { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
    public string Password { get; set; } = string.Empty;
}