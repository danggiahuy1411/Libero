using System.ComponentModel.DataAnnotations;

namespace Libero.Shared.DTOs;

public record CatalogPage(int Total, List<BookDto> Books);
public sealed class Supplier
{
    public int Id { get; set; }
    [Required, MaxLength(120)] public string Name { get; set; } = "";
    [Required, MaxLength(150)] public string Contact { get; set; } = "";
    public bool Active { get; set; } = true;
    public override string ToString() => $"#{Id} · {Name} · {Contact} {(Active ? "" : "(Ngừng nhập)")}";
}

public record SupplyLine([Range(1,int.MaxValue)] int BookId, [Range(1,100000)] int Quantity,
    [Range(1,100000000)] int Cost, [Range(1,100000000)] int? OpeningCost = null);
public record Receive(int SupplierId, [Required,MaxLength(50)] string Number,
    [Required,MinLength(1),MaxLength(200)] List<SupplyLine> Lines);
public record StockChoice(int Id,string Title,int CategoryId,string Category,int Stock, decimal? Cost)
{
    public override string ToString() => $"#{Id} {Title} · DM {CategoryId} {Category} · Tồn {Stock} · Vốn {Cost:N2}";
}
public record Margin(decimal Sales, decimal Cost, decimal MissingSales, long MissingUnits)
{
    public override string ToString() => $"Tiền sách {Sales:N0} đ · Giá vốn đã biết {Cost:N0} đ\nLãi gộp phần đủ dữ liệu {Sales-MissingSales-Cost:N0} đ · Thiếu vốn {MissingUnits:N0} cuốn ({MissingSales:N0} đ)";
}
public record ReceiptRow(int Id,string Number,string SupplierName,int StaffId,decimal Total,string Details,DateTime CreatedAt)
{
    public override string ToString() => $"{CreatedAt.AddHours(7):dd/MM/yyyy HH:mm} · {Number} · {SupplierName} · NV #{StaffId} · {Total:N0} đ\n{Details}";
}
public record AuditRow(long Id,int ActorId,string Role,string Action,int Status,DateTime CreatedAt)
{
    public override string ToString() => $"{CreatedAt.AddHours(7):dd/MM/yyyy HH:mm:ss} · {Role} #{ActorId} · {Action} · HTTP {Status}";
}
public record BillLine(int Id,string Title,int Qty,decimal Price,decimal Discount,int Requested);
public record Bill(int Id,DateTime Date,string Buyer,string Method,decimal Shipping,decimal Discount,
    decimal Total,decimal Refunded,List<BillLine> Lines)
{
    public decimal? CashTendered { get; init; }
    public int? ShiftId { get; init; }
}
