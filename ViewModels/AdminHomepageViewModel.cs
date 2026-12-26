using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;
using Microsoft.Win32;

namespace Libero.ViewModels;

public record RevenueBar(string Label, decimal Revenue, int Sales, double Percent);

public abstract partial class SalesViewModel(AdminService api) : RemotePage
{
    protected static DateTime Today => DateTime.UtcNow.AddHours(7).Date;
    [ObservableProperty] private DateTime? from = new DateTime(Today.Year, Today.Month, 1);
    [ObservableProperty] private DateTime? to = Today;
    [ObservableProperty] private SalesReport? report;
    [ObservableProperty] private List<RevenueBar> bars = [];
    public string Period => Report == null ? "" : $"{Report.From:dd/MM/yyyy} – {Report.To:dd/MM/yyyy}  ·  UTC+7";
    public string Comparison => Report == null ? "" : Report.PriorRevenue == 0
        ? "Kỳ trước không có doanh thu"
        : $"{(Report.Revenue / Report.PriorRevenue - 1):+0.0%;-0.0%;0%} so với kỳ trước cùng số ngày";
    public long Units => Report?.Products.Sum(b => b.Units) ?? 0;
    public long Stock => Report?.Stock.Sum(c => c.Units) ?? 0;
    public int Users => Report == null ? 0 : Report.Admins + Report.Staff + Report.Customers;
    public IEnumerable<ProductSales> Top => Report?.Products.Take(5) ?? [];
    public string Snapshot => Report == null ? "" :
        $"Hiện trạng lúc {Report.GeneratedAt.AddHours(7):HH:mm dd/MM/yyyy} (UTC+7)";
    public bool HasReport => Report != null;

    protected override async Task Load()
    {
        if (From == null || To == null || From.Value.Year < 2000 || To.Value.Year >= 9999 ||
            To.Value.Date < From.Value.Date || (To.Value.Date - From.Value.Date).Days >= 366)
        {
            Message = "Chọn khoảng từ 1 đến 366 ngày, bắt đầu từ năm 2000.";
            return;
        }
        Report = await api.Report(DateOnly.FromDateTime(From.Value), DateOnly.FromDateTime(To.Value));
        var trend = Report.Trend;
        int bucket = (int)Math.Ceiling(trend.Count / 12d);
        var chunks = trend.Chunk(bucket).ToList();
        decimal max = Math.Max(1m, chunks.Max(c => c.Sum(p => p.Revenue)));
        Bars = chunks.Select(c =>
        {
            var revenue = c.Sum(p => p.Revenue);
            var label = c.Length == 1 ? $"{c[0].Date:dd/MM}" : $"{c[0].Date:dd/MM} – {c[^1].Date:dd/MM}";
            return new RevenueBar(label, revenue, c.Sum(p => p.Sales), (double)(100m * revenue / max));
        }).ToList();
        foreach (var property in new[] { nameof(Period), nameof(Comparison), nameof(Units), nameof(Stock),
            nameof(Users), nameof(Top), nameof(Snapshot), nameof(HasReport) }) OnPropertyChanged(property);
        Message = Report.Completed == 0 ? "Kỳ này chưa có đơn hoàn thành." : "";
    }
}

public sealed class AdminHomepageViewModel : SalesViewModel
{
    public AdminHomepageViewModel(AdminService api) : base(api) => _ = Refresh();
}

public partial class AdminReportsViewModel : SalesViewModel
{
    public AdminReportsViewModel(AdminService api) : base(api) => _ = Refresh();

    [RelayCommand]
    private async Task Preset(string key)
    {
        To = Today;
        From = key switch
        {
            "7" => Today.AddDays(-6),
            "30" => Today.AddDays(-29),
            "year" => new DateTime(Today.Year, 1, 1),
            _ => new DateTime(Today.Year, Today.Month, 1)
        };
        await Refresh();
    }

    [RelayCommand]
    private async Task Export(string type)
    {
        if (Report is not { } report) return;
        bool pdf = type == "pdf";
        var dialog = new SaveFileDialog
        {
            FileName = $"Libero_{report.From:yyyyMMdd}_{report.To:yyyyMMdd}",
            DefaultExt = type, Filter = pdf ? "PDF|*.pdf" : "Excel|*.xlsx"
        };
        if (dialog.ShowDialog() != true) return;
        await Run(async () =>
        {
            try
            {
                await Task.Run(() => ReportWriter.Write(report, dialog.FileName, pdf));
                Message = $"Đã xuất {dialog.FileName}";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(ex.ToString());
                Message = "Không thể xuất báo cáo. Hãy kiểm tra thư mục và đóng tệp đang mở.";
            }
        });
    }
}
