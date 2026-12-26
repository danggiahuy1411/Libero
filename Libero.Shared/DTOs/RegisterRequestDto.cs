using System.ComponentModel.DataAnnotations;

namespace Libero.Shared.DTOs;

public class RegisterRequestDto
{
    [Required]
    [MaxLength(50)]
    public string Username { get; set; } = string.Empty;

    [Required]
    [StringLength(128, MinimumLength = 8)]
    public string Password { get; set; } = string.Empty;

    [Required]
    [RegularExpression(ShopRules.PhonePattern, ErrorMessage = ShopRules.PhoneMessage)]
    public string Phone { get; set; } = string.Empty;
}
