using System.ComponentModel.DataAnnotations;

namespace Libero.Shared.DTOs;

public record MemberMatch(int Id,string Name);
public record MemberRow(int Id,string Username,string Name,string? Phone,string? Email,bool Active,Guid Version)
{
    public override string ToString() => $"#{Id} · {Name} · {Phone} · {Username}{(Active ? "" : " · Đã khóa")}";
}
public record MemberEdit([Required,MaxLength(100)] string Name,[Required,RegularExpression(ShopRules.PhonePattern)] string Phone,
    string PreviousName,string? PreviousPhone,Guid Version);
public record MemberPurchase(int Id,DateTime Date,string Method,string Status,decimal Total,decimal Refund)
{
    public string Channel => Method=="Cash" ? "Tại quầy" : $"Trực tuyến · {Method}";
    public string State => Status switch {
        "Completed"=>"Đã giao", "Pending"=>"Chờ xác nhận","Confirmed"=>"Đã xác nhận","Shipping"=>"Đang giao",
        "Cancelled"=>"Đã hủy","Returning"=>"Đang hoàn","Returned"=>"Đã trả","DeliveryFailed"=>"Giao thất bại",_=>Status };
    public override string ToString() => $"#{Id} · {Date.AddHours(7):dd/MM/yyyy HH:mm} · {Channel} · {State} · {Total:N0} đ" +
        (Refund>0 ? $" · Hoàn {Refund:N0} đ" : "");
}
public record MemberHistory(int Completed,decimal Paid,int Points,List<MemberPurchase> Orders)
{
    public string Tier => Points>=500 ? "Vàng" : Points>=100 ? "Bạc" : "Thành viên";
}
public record CheckLine(string Area,int Id,decimal Expected,decimal Actual)
{
    public override string ToString() => $"{Area} #{Id} · Dự kiến {Expected:N0} · Ghi nhận {Actual:N0}";
}
public record LedgerLine(int Id,DateTime At,string Kind,decimal Amount,string Note,int? Receipt);
public record FinanceReport(DateOnly From,DateOnly To,DateTime GeneratedAt,IncomeStatement Statement,
    List<LedgerLine> Ledger,List<Debt> Debts,List<TillShift> Shifts,List<CheckLine> Issues);
