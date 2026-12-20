using System.ComponentModel.DataAnnotations;

namespace Libero.Shared.DTOs;

public class RegisterRequestDto
{
    [Required]
    [MaxLength(50)]
    public string Username { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;

    [Required]
    [MaxLength(20)]
    public string Phone { get; set; } = string.Empty;
}
