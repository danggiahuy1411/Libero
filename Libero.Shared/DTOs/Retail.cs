using System.ComponentModel.DataAnnotations;

namespace Libero.Shared.DTOs;

[Flags]
public enum Capability { None=0, Catalog=1, Inventory=2, Orders=4, Purchasing=8, Register=16, Spreadsheet=32, Legacy=15, All=63 }
public record Assignment(int Id,string Username,Capability Rights)
{
    public override string ToString() => $"#{Id} · {Username}";
}

public sealed class TillShift
{
    public int Id { get; set; }
    public int OperatorId { get; set; }
    public DateTime Opened { get; set; } = DateTime.UtcNow;
    public DateTime? Closed { get; set; }
    public decimal Opening { get; set; }
    public decimal Sales { get; set; }
    public decimal? Counted { get; set; }
    public string? Note { get; set; }
    public decimal Expected => Opening+Sales;
    public override string ToString() => $"Ca #{Id} · NV {OperatorId} · {Opened.AddHours(7):dd/MM/yyyy HH:mm} · Đầu ca {Opening:N0} · Bán {Sales:N0} · Phải có {Expected:N0}" +
        (Closed == null ? " · Đang mở" : $" · Chốt {Closed.Value.AddHours(7):HH:mm} · Đếm {Counted:N0} · Lệch {Counted-Expected:N0} · {Note}");
}

public record ShiftCash(decimal Amount,[MaxLength(180)] string? Note=null);
public record CounterBook(int Id,string? Isbn,string Title,decimal Price,int Stock)
{
    public override string ToString() => $"#{Id} · {Isbn} · {Title} · {Price:N0} đ · Tồn {Stock}";
}
public record SaleRequest(Guid Token,int ShiftId, decimal Cash, [Required,MinLength(1),MaxLength(200)] List<QuoteLine> Items,
    [MaxLength(20)] string? Phone=null,int? MemberId=null);
public record SaleResult(int Id,decimal Total,decimal Change)
{
    public override string ToString() => $"Đơn #{Id} · Thu {Total:N0} đ · Trả lại {Change:N0} đ";
}
public record MoneyRequest(Guid Token,[Required] string Kind,decimal Amount,[Required,MaxLength(160)] string Note,int? ReceiptId=null);
public sealed class MoneyEntry
{
    public int Id { get; set; }
    public Guid Token { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int ActorId { get; set; }
    public required string Kind { get; set; }
    public decimal Amount { get; set; }
    public required string Note { get; set; }
    public int? ReceiptId { get; set; }
    public string Label => Kind switch { "Supplier"=>$"Trả NCC · Phiếu #{ReceiptId}", "Income"=>"Thu khác",
        "Expense"=>"Chi phí", "Tax"=>"Thuế", _=>Kind };
    public override string ToString() => $"#{Id} · {CreatedAt.AddHours(7):dd/MM/yyyy HH:mm} · NV #{ActorId} · {Label} · {Amount:N0} đ · {Note}";
}
public record Debt(int Id,string Number,string Supplier,decimal Amount,decimal Paid)
{
    public decimal Due => Amount-Paid;
    public override string ToString() => $"#{Id} {Supplier} · {Number} · {Amount:N0} đ · Đã trả {Paid:N0} · Còn {Due:N0} đ";
}
public record IncomeStatement(Margin Margin,decimal Freight,decimal Income,decimal Expenses,decimal Tax,decimal Settlements)
{
    public decimal? Net => Margin.MissingUnits == 0 ? Margin.Sales-Margin.Cost+Freight+Income-Expenses-Tax : null;
    public override string ToString() => $"{Margin}\nPhí giao thu {Freight:N0} · Thu khác {Income:N0} · Chi phí {Expenses:N0} · Thuế {Tax:N0} đ\n" +
        (Net.HasValue ? $"Lãi ròng {Net:N0} đ" : "Chưa đủ giá vốn để tính lãi ròng") + $" · Đã trả NCC {Settlements:N0} đ";
}
public record ImportRow(string Isbn,string Title,string Author,int CategoryId,decimal Price,int Quantity,decimal UnitCost);
public record ImportBatch([Required,MinLength(1),MaxLength(1000)] List<ImportRow> Rows,bool Commit);
public record ImportResult(int Count,List<string> Errors);
public record Restock(int Id,string Title,int Stock,long Sold,long Suggested)
{
    public override string ToString() => $"#{Id} · {Title} · Tồn {Stock} · Bán 30 ngày {Sold} · Nên nhập {Suggested}";
}

public static class IsbnCode
{
    public static string? Normalize(string? raw)
    {
        string value = (raw ?? "").Replace("-","").Replace(" ","").Trim().ToUpperInvariant();
        if (value.Length == 10)
        {
            if (!value[..9].All(char.IsAsciiDigit) || !(char.IsAsciiDigit(value[9]) || value[9]=='X') ||
                value.Select((c,i) => (10-i)*(c=='X'?10:c-'0')).Sum()%11 != 0) return null;
            value = "978"+value[..9];
            return value+Check(value);
        }
        return value.Length==13 && value.All(char.IsAsciiDigit) && (value.StartsWith("978") || value.StartsWith("979"))
            && Check(value[..12]) == value[12]-'0' ? value : null;
    }
    private static int Check(string digits) => (10-digits.Select((c,i) => (c-'0')*(i%2==0?1:3)).Sum()%10)%10;
}