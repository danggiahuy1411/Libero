using System.ComponentModel.DataAnnotations;

namespace Libero.Shared.DTOs;

public sealed class Promotion
{
    [Key, RegularExpression("^[A-Z0-9]{3,20}$")] public string Code { get; set; } = "";
    [Range(1, 90)] public int Percent { get; set; }
    [Range(0, 100000000)] public int Minimum { get; set; }
    public DateTime EndsUtc { get; set; }
    public int? BookId { get; set; }
    public int? CategoryId { get; set; }
    public bool Active { get; set; } = true;
    public override string ToString() => $"{Code} {(BookId != null ? $"· Sách #{BookId}" : CategoryId != null ? $"· DM #{CategoryId}" : "")} · Giảm {Percent}% từ {Minimum:N0} đ · Hết hạn {EndsUtc.AddHours(7):dd/MM/yyyy HH:mm} {(Active ? "" : "· Tắt")}";
}

public record Pricing(decimal Goods, decimal Discount, decimal Shipping, int Points, string Tier)
{
    public decimal Total => Goods - Discount + Shipping;
    public override string ToString() => $"Tiền sách {Goods:N0} đ · Giảm {Discount:N0} đ · Phí giao {Shipping:N0} đ\nTổng {Total:N0} đ · {Tier} ({Points:N0} điểm)";
}
public record ServiceCase(int Id, string Status, decimal Total, string Payment, string State, string? Reason, string? Evidence, string? Code, decimal Discount, decimal Shipping)
{
    public decimal Refund { get; init; }
    private static string Label(string value) => value switch
    {
        "Pending" => "Chờ xác nhận", "Confirmed" => "Đã xác nhận", "Shipping" => "Đang giao",
        "Completed" => "Đã giao", "Cancelled" => "Đã hủy", "DeliveryFailed" => "Giao thất bại",
        "Returning" => "Đang hoàn", "Returned" => "Đã hoàn hàng", "Return" => "Yêu cầu trả",
        "Exchange" => "Yêu cầu đổi", "Exchanged" => "Đã đổi", "RefundDue" => "Chờ hoàn tiền",
        "Refunded" => "Đã hoàn tiền", "PartialRefund" => "Hoàn một phần", "Rejected" => "Từ chối", _ => value
    };
    public override string ToString() => $"#{Id} · {Label(Status)} · {Payment} · {Total:N0} đ · {Label(State)} {(Refund > 0 ? $"· Khoản hoàn {Refund:N0} đ" : "")}\n{Code}  Giảm {Discount:N0} đ · Giao {Shipping:N0} đ  {Reason} {Evidence}";
}
public record CaseAction([Required] string Action, [Required, MaxLength(200)] string Note, Dictionary<int,int>? Quantities = null);
public record Moderation(int Id, string Title, int Stars, string Comment, bool Hidden)
{
    public override string ToString() => $"{(Hidden ? "Ẩn" : "Hiện")} · {Title} · {Stars} ★\n{Comment}";
}
