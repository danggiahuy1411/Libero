namespace Libero.Shared.DTOs;

public static class ShopRules
{
    public const string PhonePattern = @"^[+]?[0-9]{9,15}\z";
    public const string PhoneMessage = "Số điện thoại cần 9–15 chữ số, có thể bắt đầu bằng dấu +.";
    public static bool IsWholeVnd(decimal value) => value == decimal.Truncate(value);
}
