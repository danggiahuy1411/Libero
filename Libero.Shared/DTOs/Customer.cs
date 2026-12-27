using System.ComponentModel.DataAnnotations;

namespace Libero.Shared.DTOs;

public record EmailState(string? Email, bool Verified);
public record EmailRequest([Required, EmailAddress, MaxLength(255)] string Email);
public record VerifyEmail([Required, RegularExpression("[0-9]{6}")] string Code);
public record PasswordReset([Required, EmailAddress, MaxLength(255)] string Email,
    [Required, RegularExpression("[0-9]{6}")] string Code, [Required, StringLength(128, MinimumLength = 8)] string Password);
public record AddressInput([Required, MaxLength(100)] string Receiver,
    [Required, RegularExpression(ShopRules.PhonePattern)] string Phone, [Required, MaxLength(255)] string Address, bool IsDefault);
public record SavedAddress(int Id, string Receiver, string Phone, string Address, bool IsDefault)
{
    public string Label => $"{(IsDefault ? "★ " : "")}{Receiver} · {Phone} · {Address}";
}
public record ReviewInput([Range(1, 5)] int Stars, [Required, MaxLength(1000)] string Comment);
public record ReaderReview(int Stars, string Comment, DateTime CreatedAt)
{
    public string Heading => $"{new string('★', Stars)}   ·   {CreatedAt.ToUniversalTime().AddHours(7):dd/MM/yyyy}";
}
public record BookExtras(bool CanReview, List<ReaderReview> Reviews, List<int> Related);
