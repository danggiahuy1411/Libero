using Libero.Services;
using Libero.Shared.DTOs;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;

namespace Libero.Views;

public partial class BillWindow : Window
{
    private readonly Bill bill;
    private readonly Dictionary<int,TextBox> fields = [];
    public Dictionary<int,int> Selected { get; } = new();

    public BillWindow(Bill bill, bool choose)
    {
        InitializeComponent();
        this.bill = bill;
        Accept.Visibility = choose ? Visibility.Visible : Visibility.Collapsed;
        void Label(string text) => Body.Children.Add(new TextBlock { Text=text,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,4) });
        foreach (var row in InvoiceWriter.Rows(bill).Take(3)) Label(row);
        foreach (var line in bill.Lines)
        {
            Label($"#{line.Id} · {line.Title} · {line.Qty} × {line.Price:N0} đ · Giảm {line.Discount:N0} đ");
            if (!choose) { if (line.Requested > 0) Label($"Số lượng yêu cầu đổi trả · {line.Requested}"); continue; }
            var field = new TextBox { Text="0", Width=100,HorizontalAlignment=HorizontalAlignment.Left };
            fields.Add(line.Id,field);
            Body.Children.Add(field);
        }
        foreach (var row in InvoiceWriter.Rows(bill).Skip(3+2*bill.Lines.Count)) Label(row);
        if (choose) Info.Text="Nhập số cuốn đổi trả từng dòng. Giữ 0 với sách muốn giữ lại. Mỗi đơn gửi một yêu cầu.";
    }

    private void Choose(object sender,RoutedEventArgs e)
    {
        Selected.Clear();
        foreach (var l in bill.Lines)
        {
            if (!int.TryParse(fields[l.Id].Text,out var qty) || qty < 0 || qty > l.Qty)
            { Info.Text=$"Sách #{l.Id} chỉ chọn được từ 0 đến {l.Qty}."; return; }
            if (qty > 0) Selected.Add(l.Id,qty);
        }
        if (Selected.Count == 0) { Info.Text="Chọn ít nhất một cuốn."; return; }
        DialogResult=true;
    }

    private void Pdf(object sender,RoutedEventArgs e)
    {
        var save = new SaveFileDialog { FileName=$"Libero-{bill.Id}.pdf",Filter="PDF|*.pdf" };
        if (save.ShowDialog(this) != true) return;
        try { InvoiceWriter.Pdf(bill,save.FileName); Info.Text="Đã lưu phiếu."; }
        catch (Exception) { Info.Text="Không thể ghi PDF. Kiểm tra tệp đang mở hoặc quyền ghi."; }
    }

    private void Print(object sender,RoutedEventArgs e)
    {
        try { InvoiceWriter.Print(bill); }
        catch (Exception) { Info.Text="Không thể in. Kiểm tra máy in."; }
    }
}