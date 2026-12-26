using Libero.Services;
using Libero.Shared.DTOs;
using System.Windows;
using System.Windows.Controls;

namespace Libero.Views;

public partial class OperationsWindow : Window
{
    private readonly ShoppingService shop;
    private readonly List<(SupplyLine Line,string Title)> draft = [];

    public OperationsWindow(ShoppingService service,bool admin)
    {
        InitializeComponent();
        shop=service;
        SuppliersTab.Visibility=ProfitTab.Visibility=AuditTab.Visibility=admin ? Visibility.Visible : Visibility.Collapsed;
        End.SelectedDate=DateTime.UtcNow.AddHours(7).Date;
        Start.SelectedDate=End.SelectedDate.Value.AddDays(1-End.SelectedDate.Value.Day);
        Loaded += async (_,_) => await Run(async () =>
        {
            await Vendors();
            await SearchBooks();
            Receipts.ItemsSource=await shop.Receipts(null);
            if (admin) Events.ItemsSource=await shop.Audit(null);
        });
    }

    private async Task Run(Func<Task> work)
    {
        Body.IsEnabled=false;
        Message.Text="";
        try { await work(); }
        catch (Exception ex) { Message.Text=ShoppingService.Error(ex); }
        finally { Body.IsEnabled=true; }
    }

    private async Task Vendors()
    {
        var all=await shop.Suppliers();
        Suppliers.ItemsSource=all;
        Vendor.ItemsSource=all.Where(v => v.Active).ToList();
    }

    private void SelectVendor(object sender,SelectionChangedEventArgs e)
    {
        var supplier=Suppliers.SelectedItem as Supplier ?? new Supplier();
        SupplierName.Text=supplier.Name;
        Contact.Text=supplier.Contact;
        Active.IsChecked=supplier.Active;
    }

    private void New(object sender,RoutedEventArgs e)
    {
        Suppliers.SelectedIndex=-1;
        SupplierName.Clear();
        Contact.Clear();
        Active.IsChecked=true;
    }

    private async void Save(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        await shop.SaveSupplier(new Supplier { Id=(Suppliers.SelectedItem as Supplier)?.Id ?? 0,
            Name=SupplierName.Text.Trim(), Contact=Contact.Text.Trim(), Active=Active.IsChecked == true });
        await Vendors();
        New(sender,e);
        Message.Text="Đã lưu nhà cung cấp.";
    });

    private async Task SearchBooks()
    {
        Books.ItemsSource=await shop.Stock(Query.Text.Trim());
        Books.SelectedIndex=Books.Items.Count > 0 ? 0 : -1;
        Opening.Clear();
    }
    private async void Search(object sender,RoutedEventArgs e) => await Run(SearchBooks);

    private void Render()
    {
        Preview.ItemsSource=draft.Select(d => $"#{d.Line.BookId} {d.Title} · {d.Line.Quantity} × {d.Line.Cost:N0} đ · Vốn đầu kỳ {d.Line.OpeningCost:N0}").ToList();
        Total.Text=$"Tổng nhập {draft.Sum(d => (decimal)d.Line.Quantity*d.Line.Cost):N0} đ";
    }

    private void Add(object sender,RoutedEventArgs e)
    {
        if (Books.SelectedItem is not StockChoice book || !int.TryParse(Quantity.Text,out var qty) || qty is <1 or >100000 ||
            !int.TryParse(Cost.Text,out var cost) || cost is <1 or >100000000)
        { Message.Text="Chọn sách, nhập số lượng và giá nhập bằng số nguyên dương."; return; }
        if (draft.Any(d => d.Line.BookId==book.Id)) { Message.Text="Sách đã có trong phiếu."; return; }
        int? initial=null;
        if (book.Cost == null && book.Stock > 0)
        {
            if (!int.TryParse(Opening.Text,out var value) || value is <1 or >100000000)
            { Message.Text="Cần giá vốn mỗi cuốn đang tồn trước lần nhập đầu tiên."; return; }
            initial=value;
        }
        draft.Add((new SupplyLine(book.Id,qty,cost,initial),book.Title));
        Message.Text="";
        Opening.Clear();
        Cost.Clear();
        Render();
    }

    private void Remove(object sender,RoutedEventArgs e)
    {
        if (Preview.SelectedIndex < 0) return;
        draft.RemoveAt(Preview.SelectedIndex);
        Render();
    }

    private async void Post(object sender,RoutedEventArgs e)
    {
        if (Vendor.SelectedItem is not Supplier supplier || string.IsNullOrWhiteSpace(Number.Text) || draft.Count == 0)
        { Message.Text="Chọn nhà cung cấp, nhập số phiếu và thêm sách."; return; }
        if (MessageBox.Show(this,$"{supplier.Name} · {Number.Text}\n{Total.Text}\nGhi phiếu và cập nhật kho?",
            "Xác nhận nhập",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
        await Run(async () =>
        {
            await shop.Receive(new Receive(supplier.Id,Number.Text.Trim(),draft.Select(d => d.Line).ToList()));
            draft.Clear();
            Render();
            Number.Clear();
            Message.Text="Đã nhập kho.";
            await SearchBooks();
            Receipts.ItemsSource=await shop.Receipts(null);
        });
    }

    private async void Profit(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        if (Start.SelectedDate is not DateTime from || End.SelectedDate is not DateTime to || from > to || (to-from).Days > 365)
        { Message.Text="Chọn khoảng từ 1 đến 366 ngày."; return; }
        Result.Text=(await shop.Profit(from,to)).ToString();
    });

    private async void Audit(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        var rows=await shop.Audit(((Button)sender).Tag == null ? null : Events.Items.OfType<AuditRow>().LastOrDefault()?.Id);
        if (rows.Count > 0) Events.ItemsSource=rows; else Message.Text="Không còn bản ghi.";
    });

    private async void History(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        var rows=await shop.Receipts(((Button)sender).Tag == null ? null : Receipts.Items.OfType<ReceiptRow>().LastOrDefault()?.Id);
        if (rows.Count > 0) Receipts.ItemsSource=rows; else Message.Text="Không còn phiếu.";
    });
}