using Libero.Services;
using Libero.Shared.DTOs;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Libero.Views;

public partial class RetailWindow
{
    private FinanceReport? snapshot;
    private string memberFilter="";
    private readonly List<MemberRow> customers=[];
    private readonly List<MemberPurchase> history=[];

    private void InvalidateReport()
    {
        snapshot=null;
        ExcelReport.IsEnabled=PdfReport.IsEnabled=false;
        Statement.Text="Chọn khoảng ngày và bấm Xem báo cáo.";
        Issues.ItemsSource=null;
        Checks.Text="";
    }

    private async void Report(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        InvalidateReport();
        if (From.SelectedDate is not DateTime start || To.SelectedDate is not DateTime end ||
            end<start || (end-start).Days>365) { Message.Text="Chọn kỳ từ 1 đến 366 ngày."; return; }
        snapshot=await shop.Financials(start,end);
        Statement.Text=snapshot.Statement.ToString();
        Issues.ItemsSource=snapshot.Issues;
        Checks.Text=$"Đối soát toàn hệ thống lúc {snapshot.GeneratedAt.AddHours(7):HH:mm dd/MM/yyyy} · {snapshot.Issues.Count} chênh lệch";
        ExcelReport.IsEnabled=PdfReport.IsEnabled=true;
    });

    private async void SaveReport(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        if (snapshot is not FinanceReport report) return;
        bool pdf=sender==PdfReport;
        var save=new SaveFileDialog { Filter=pdf?"PDF|*.pdf":"Excel|*.xlsx",
            FileName=$"Libero-TaiChinh-{report.From:yyyyMMdd}-{report.To:yyyyMMdd}" };
        if (save.ShowDialog(this)!=true) return;
        try
        {
            await Task.Run(()=>ReportWriter.Write(report,save.FileName,pdf));
            Message.Text="Đã xuất báo cáo theo số liệu đang hiển thị.";
        }
        catch (Exception) { Message.Text="Không ghi được báo cáo. Đóng tệp nếu đang mở rồi thử lại."; }
    });

    private async Task LoadMembers(bool append,int? select=null)
    {
        var filter=MemberQuery.Text.Trim();
        append=append && filter==memberFilter;
        var rows=await shop.Members(filter,append?customers.LastOrDefault()?.Id:null);
        if (!append) customers.Clear();
        memberFilter=filter;
        customers.AddRange(rows);
        Members.ItemsSource=customers.ToList();
        Members.SelectedItem=customers.FirstOrDefault(c=>c.Id==select);
        MoreMembers.IsEnabled=rows.Count==50;
        if (customers.Count==0) Message.Text="Không tìm thấy khách hàng.";
    }

    private async void SearchMembers(object sender,RoutedEventArgs e) => await Run(()=>LoadMembers(sender==MoreMembers));
    private void MemberKey(object sender,KeyEventArgs e)
    {
        if (e.Key==Key.Enter) { e.Handled=true; SearchMembers(sender,e); }
    }

    private async void MemberSelected(object sender,SelectionChangedEventArgs e)
    {
        Profile.IsEnabled=false;
        MemberStats.Text=MemberName.Text=MemberPhone.Text=MemberEmail.Text="";
        MemberLabel.Text="Chọn khách hàng";
        LockMember.Content="Khóa";
        history.Clear();
        MemberOrders.ItemsSource=null;
        if (Members.SelectedItem is not MemberRow row) return;
        MemberLabel.Text=$"#{row.Id} · {row.Username}";
        MemberEmail.Text=row.Email ?? "Chưa có email";
        MemberName.Text=row.Name;
        MemberPhone.Text=row.Phone ?? "";
        LockMember.Content=row.Active?"Khóa tài khoản":"Mở khóa";
        try { await ReadHistory(row,false); }
        catch (Exception ex) { if (ReferenceEquals(Members.SelectedItem,row)) Message.Text=ShoppingService.Error(ex); }
    }

    private async Task ReadHistory(MemberRow row,bool append)
    {
        var data=await shop.History(row.Id,append?history.LastOrDefault()?.Id:null);
        if (!ReferenceEquals(Members.SelectedItem,row)) return;
        history.AddRange(data.Orders);
        MemberOrders.ItemsSource=history.ToList();
        OlderOrders.IsEnabled=data.Orders.Count==50;
        MemberStats.Text=$"{data.Tier} · {data.Points:N0} điểm · {data.Completed} đơn đã giao còn doanh thu · {data.Paid:N0} đ";
        Profile.IsEnabled=true;
    }

    private async void LoadHistory(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        if (Members.SelectedItem is MemberRow row) await ReadHistory(row,true);
    });

    private async void MemberBill(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        if (MemberOrders.SelectedItem is not MemberPurchase { Status:"Completed" } order)
        { Message.Text="Chọn đơn đã giao để xem phiếu."; return; }
        new BillWindow(await shop.Invoice(order.Id),false) {Owner=this}.ShowDialog();
    });

    private async void SaveMember(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        if (Members.SelectedItem is not MemberRow row || !Confirm($"Lưu thông tin liên hệ của {row.Username}?")) return;
        await shop.EditMember(row.Id,new MemberEdit(MemberName.Text.Trim(),MemberPhone.Text.Trim(),row.Name,row.Phone,row.Version));
        MemberQuery.Text=row.Username;
        await LoadMembers(false,row.Id);
        Message.Text="Đã lưu hồ sơ.";
    });

    private async void ToggleMember(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        if (Members.SelectedItem is not MemberRow row || !Confirm($"{LockMember.Content} {row.Username}?")) return;
        await shop.ChangeMember(row);
        MemberQuery.Text=row.Username;
        await LoadMembers(false,row.Id);
        Message.Text="Đã cập nhật trạng thái tài khoản.";
    });
}