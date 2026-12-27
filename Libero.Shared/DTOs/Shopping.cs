using System.ComponentModel.DataAnnotations;

namespace Libero.Shared.DTOs;

public record CartLine(BookDto Book, int Quantity)
{
    public decimal Subtotal => Book.Price * Quantity;
}

public record QuantityRequest([Range(1, int.MaxValue)] int Quantity);
public record QuoteLine(int BookId, int Quantity, decimal UnitPrice);

public sealed class CheckoutRequest
{
    [MaxLength(20)] public string? Coupon { get; set; }
    public bool Express { get; set; }
    public bool Online { get; set; }
    public decimal? ExpectedTotal { get; set; }
    [Required, MaxLength(100)] public string ReceiverName { get; set; } = "";
    [Required, RegularExpression(ShopRules.PhonePattern)] public string Phone { get; set; } = "";
    [Required, MaxLength(255)] public string ShippingAddress { get; set; } = "";
    [MaxLength(500)] public string? Note { get; set; }
    [Required, MinLength(1)] public List<QuoteLine> Items { get; set; } = [];
}

public record OrderLine(int BookId, string Title, int Quantity, decimal UnitPrice)
{
    public decimal Subtotal => Quantity * UnitPrice;
}

public record Purchase(int Id, DateTime OrderDate, string Status, decimal TotalPrice,
    string? ReceiverName, string Phone, string ShippingAddress, string? Note,
    string PaymentMethod, List<OrderLine> Items)
{
    public bool Express { get; init; }
    public bool PaidOnline { get; init; }
    public string Delivery => PaymentMethod=="Cash" ? "Nhận tại quầy" : Express ? "Giao nhanh" : "Giao tiêu chuẩn";
    public List<OrderStep> History { get; init; } = [];
}
public record OrderStep(DateTime CreatedAt, string Status, string? Reason);
