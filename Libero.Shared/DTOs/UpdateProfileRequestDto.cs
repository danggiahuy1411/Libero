using System.ComponentModel.DataAnnotations;

namespace Libero.Shared.DTOs;

public class UpdateProfileRequestDto
{
    [Required]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [MaxLength(255)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [RegularExpression(ShopRules.PhonePattern, ErrorMessage = ShopRules.PhoneMessage)]
    public string Phone { get; set; } = string.Empty;

    [Required]
    [MaxLength(255)]
    public string Address { get; set; } = string.Empty;

    [MaxLength(30)]
    public string? IdentityCard { get; set; } = string.Empty;
}
