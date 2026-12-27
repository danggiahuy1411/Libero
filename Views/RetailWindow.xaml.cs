using Libero.Services;
using Libero.Shared.DTOs;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Libero.Views;

public partial class RetailWindow : Window
{
    private readonly ShoppingService shop;
    private readonly bool admin;
    private Assignment? access;
    private TillShift? shift;
    private readonly Dictionary<int,(CounterBook Book,int Qty)> cart=new();
    private List<ImportRow> preview=[];
    private SaleRequest? sale;
    private MoneyRequest? payment;
    private int last;
    private decimal Due => cart.Values.Sum(line=>line.Book.Price*line.Qty);

    public RetailWindow(ShoppingService service,bool admin)
    {
        InitializeComponent();
        shop=service;
        this.admin=admin;
        To.SelectedDate=DateTime.UtcNow.AddHours(7).Date;
        From.SelectedDate=To.SelectedDate.Value.AddDays(1-To.SelectedDate.Value.Day);
        foreach (TabItem tab in Tabs.Items) tab.Visibility=Visibility.Collapsed;
        From.SelectedDateChanged+=(_,_)=>InvalidateReport();
        To.SelectedDateChanged+=(_,_)=>InvalidateReport();
        Loaded+=Reload;
    }

    private bool Confirm(string text) => MessageBox.Show(this,text,"Xác nhận",MessageBoxButton.YesNo,
        MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;

    private async Task Run(Func<Task> task)
    {
        if (!Body.IsEnabled) return;
        Body.IsEnabled=false;
        Message.Text="";
        try { await task(); }
        catch (System.IO.InvalidDataException ex) { Message.Text=ex.Message; }
        catch (Exception ex) { Message.Text=ShoppingService.Error(ex); }
        finally { Body.IsEnabled=true; }
    }

    private async void Reload(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        access=await shop.Access();
        Visibility Show(Capability flag) => (access.Rights&flag)!=0 ? Visibility.Visible : Visibility.Collapsed;
        SaleTab.Visibility=ShiftTab.Visibility=Show(Capability.Register);
        RestockTab.Visibility=Show(Capability.Inventory|Capability.Purchasing);
        CatalogTab.Visibility=Show(Capability.Catalog|Capability.Spreadsheet);
        Mapping.Visibility=Show(Capability.Catalog);
        Sheet.Visibility=Show(Capability.Spreadsheet);
        MembersTab.Visibility=AccessTab.Visibility=ProfitTab.Visibility=MoneyTab.Visibility=admin ? Visibility.Visible : Visibility.Collapsed;
        var visible=Tabs.Items.OfType<TabItem>().Where(t=>t.Visibility==Visibility.Visible).ToList();
        if (Tabs.SelectedItem is not TabItem tab || !visible.Contains(tab)) Tabs.SelectedItem=visible.FirstOrDefault();
        if (visible.Count==0) Message.Text="Chưa được cấp quyền tại quầy.";
        if (SaleTab.Visibility==Visibility.Visible) await RefreshShift();
        if (RestockTab.Visibility==Visibility.Visible) Low.ItemsSource=await shop.Restock();
        if (admin)
        {
            InvalidateReport();
            Staff.ItemsSource=await shop.Operators();
            await Ledger();
            await LoadMembers(false);
        }
    });

    private async Task RefreshShift()
    {
        var shifts=await shop.Shifts();
        Shifts.ItemsSource=shifts;
        shift=shifts.FirstOrDefault(s=>s.OperatorId==access?.Id && s.Closed==null);
        Shifts.SelectedItem=shift;
        ShiftLabel.Text=shift?.ToString() ?? "Chưa mở ca · Chọn Ca bán để bắt đầu.";
        Pay.IsEnabled=shift!=null;
    }

    private async void Open(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        if (!long.TryParse(Float.Text,out var cash) || cash<0) { Message.Text="Nhập tiền đầu ca."; return; }
        if (!Confirm($"Mở ca với {cash:N0} đ?")) return;
        await shop.OpenShift(new ShiftCash(cash));
        await RefreshShift();
        Tabs.SelectedItem=SaleTab;
    });

    private async void CloseShift(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        if (Shifts.SelectedItem is not TillShift { Closed:null } chosen || !long.TryParse(Float.Text,out var cash))
        { Message.Text="Chọn ca mở và nhập số tiền thực đếm."; return; }
        if (!Confirm($"Chốt ca #{chosen.Id} · Thực đếm {cash:N0} đ · Lệch {cash-chosen.Expected:N0} đ?")) return;
        await shop.CloseShift(chosen.Id,new ShiftCash(cash,ShiftNote.Text));
        await RefreshShift();
        ShiftNote.Clear();
    });

    private void ResetSales(object sender,SelectionChangedEventArgs e) => TillOrders.ItemsSource=null;

    private async void ListSales(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        if (Shifts.SelectedItem is not TillShift selected) { Message.Text="Chọn một ca."; return; }
        TillOrders.ItemsSource=await shop.TillSales(selected.Id);
        TillOrders.SelectedIndex=TillOrders.Items.Count>0?0:-1;
        if (TillOrders.SelectedIndex<0) Message.Text="Ca chưa có giao dịch.";
    });

    private async void Reprint(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        if (TillOrders.SelectedItem is SaleResult row)
            new BillWindow(await shop.Invoice(row.Id),false) {Owner=this}.ShowDialog();
        else Message.Text="Chọn đơn cần in.";
    });

    private void Shortcut(object sender,KeyEventArgs e)
    {
        if (!Body.IsEnabled || e.IsRepeat || Keyboard.Modifiers!=ModifierKeys.None) return;
        if (e.Key==Key.F5) { e.Handled=true; Reload(sender,e); return; }
        if (Tabs.SelectedItem!=SaleTab) return;
        switch (e.Key)
        {
            case Key.F2: Query.Focus(); Query.SelectAll(); break;
            case Key.F4: Qty.Focus(); Qty.SelectAll(); break;
            case Key.F6: Cash.Focus(); Cash.SelectAll(); break;
            case Key.F9 when Pay.IsEnabled: Sell(sender,e); break;
            default: return;
        }
        e.Handled=true;
    }

    private void AddOnEnter(object sender,KeyEventArgs e)
    {
        if (e.Key==Key.Enter) { Add(sender,e); e.Handled=true; }
    }

    private void Adjust(object sender,RoutedEventArgs e) => AdjustBy(int.Parse((string)((Button)sender).Tag));
    private void AdjustBy(int change)
    {
        int index=Basket.SelectedIndex;
        if (index<0) { Message.Text="Chọn dòng cần điều chỉnh."; return; }
        var row=cart.Values.ElementAt(index);
        if (row.Qty+change<1) Remove(this,new RoutedEventArgs());
        else Insert(row.Book,change);
    }

    private void CartKey(object sender,KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Delete: Remove(sender,e); break;
            case Key.Add or Key.OemPlus: AdjustBy(1); break;
            case Key.Subtract or Key.OemMinus: AdjustBy(-1); break;
            default: return;
        }
        e.Handled=true;
    }

    private async void Scan(object sender,KeyEventArgs e)
    {
        if (e.Key!=Key.Enter) return;
        e.Handled=true;
        await Run(async () =>
        {
            if (IsbnCode.Normalize(Query.Text)==null)
            {
                Books.ItemsSource=await shop.FindBooks(Query.Text);
                Books.SelectedIndex=Books.Items.Count>0?0:-1;
                Message.Text=Books.Items.Count==0?"Không tìm thấy sách.":"Chọn sách và nhấn F4 để nhập số lượng.";
                return;
            }
            var results=await shop.FindBooks(Query.Text);
            if (results.Count==1) Insert(results[0],1);
            else Message.Text="Không tìm thấy ISBN.";
            Query.SelectAll();
        });
        Query.Focus();
    }

    private async void Search(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        Books.ItemsSource=await shop.FindBooks(Query.Text);
        Books.SelectedIndex=Books.Items.Count>0?0:-1;
        if (Books.SelectedIndex<0) Message.Text="Không tìm thấy sách.";
    });

    private void Add(object sender,RoutedEventArgs e)
    {
        if (Books.SelectedItem is CounterBook book && int.TryParse(Qty.Text,out int qty) && qty>0) Insert(book,qty);
        else Message.Text="Chọn sách và nhập số lượng.";
    }

    private void Insert(CounterBook book,int quantity)
    {
        var count=(long)cart.GetValueOrDefault(book.Id).Qty+quantity;
        if (count>book.Stock || count>100000) { Message.Text="Không đủ tồn hoặc vượt giới hạn."; return; }
        cart[book.Id]=(book,(int)count);
        Render();
        Basket.SelectedIndex=cart.Keys.ToList().IndexOf(book.Id);
        Basket.ScrollIntoView(Basket.SelectedItem);
    }

    private void Remove(object sender,RoutedEventArgs e)
    {
        if (Basket.SelectedIndex<0) return;
        int index=Basket.SelectedIndex;
        cart.Remove(cart.Keys.ElementAt(index));
        Render();
        Basket.SelectedIndex=Math.Min(index,cart.Count-1);
    }

    private void Render()
    {
        Basket.ItemsSource=cart.Values.Select(v=>new { v.Book, Detail=$"{v.Qty} × {v.Book.Price:N0} đ", Subtotal=v.Qty*v.Book.Price }).ToList();
        Total.Text=$"Tổng tiền {Due:N0} đ";
        Message.Text="";
        Change();
    }

    private void Change(object? sender=null,TextChangedEventArgs? e=null)
    {
        if (ChangeDue==null) return;
        ChangeDue.Text=long.TryParse(Cash.Text,out long cash) ? cash>=Due ? $"Trả lại {cash-Due:N0} đ" : $"Còn thiếu {Due-cash:N0} đ" : "";
    }

    private async void Sell(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        if (shift==null || cart.Count==0 || !long.TryParse(Cash.Text,out long cash) || cash<Due)
        { Message.Text="Kiểm tra ca, giỏ hàng và tiền khách đưa."; return; }
        var lines=cart.Values.Select(v=>new QuoteLine(v.Book.Id,v.Qty,v.Book.Price)).ToList();
        var member=string.IsNullOrWhiteSpace(Phone.Text)?null:await shop.Match(Phone.Text.Trim());
        var buyer=member==null?"Khách lẻ":$"Thành viên #{member.Id} · {member.Name}";
        if (!Confirm($"{buyer}\nThu {Due:N0} đ · Khách đưa {cash:N0} đ · Trả lại {cash-Due:N0} đ?")) return;
        if (sale==null || sale.ShiftId!=shift.Id || sale.Cash!=cash || sale.Phone!=Phone.Text || sale.MemberId!=member?.Id || !sale.Items.SequenceEqual(lines))
            sale=new SaleRequest(Guid.NewGuid(),shift.Id,cash,lines,Phone.Text,member?.Id);
        var result=await shop.Sell(sale);
        sale=null;
        last=result.Id;
        InvalidateReport();
        Print.IsEnabled=true;
        cart.Clear();
        Cash.Clear();
        Phone.Clear();
        Books.ItemsSource=null;
        Render();
        Message.Text=$"Đã thu {result.Total:N0} đ cho đơn #{last}. Trả khách {result.Change:N0} đ.";
        await RefreshShift();
    });

    private async void Bill(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        if (last>0) new BillWindow(await shop.Invoice(last),false) {Owner=this}.ShowDialog();
    });

    private async void Assign(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        string? code=IsbnCode.Normalize(Isbn.Text);
        if (!int.TryParse(BookId.Text,out var id) || code==null) { Message.Text="Kiểm tra mã sách và ISBN."; return; }
        var book=await shop.Book(id);
        if (!Confirm($"Gán ISBN {code} cho {book.Title}?")) return;
        await shop.AssignIsbn(id,code);
        Message.Text="Đã lưu ISBN.";
    });

    private async void Export(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        var save=new SaveFileDialog { Filter="Excel|*.xlsx",FileName="Libero-Sach.xlsx" };
        if (save.ShowDialog(this)!=true) return;
        List<ImportRow> rows=((Button)sender).Tag!=null ? [] : await shop.ExportBooks();
        await Task.Run(()=>BookSheet.Write(save.FileName,rows));
        Message.Text=$"Đã xuất {rows.Count} đầu sách.";
    });

    private async void Preview(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        var open=new OpenFileDialog { Filter="Excel|*.xlsx" };
        if (open.ShowDialog(this)!=true) return;
        Commit.IsEnabled=false;
        Rows.ItemsSource=null;
        preview=await Task.Run(()=>BookSheet.Read(open.FileName));
        var result=await shop.ImportBooks(new ImportBatch(preview,false));
        Commit.IsEnabled=result.Errors.Count==0;
        Rows.ItemsSource=result.Errors.Concat(preview.Select(r=>$"{r.Isbn} · {r.Title} · {r.Author} · DM {r.CategoryId} · {r.Price:N0} đ · Tồn {r.Quantity} · Vốn {r.UnitCost:N0}")).ToList();
        Message.Text=$"{result.Count} dòng hợp lệ · {result.Errors.Count} lỗi.";
    });

    private async void Import(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        if (!Confirm($"Nhập {preview.Count} đầu sách và tồn đầu kỳ?")) return;
        var result=await shop.ImportBooks(new ImportBatch(preview,true));
        Commit.IsEnabled=false;
        Rows.ItemsSource=result.Errors;
        Message.Text=result.Errors.Count==0 ? $"Đã nhập {result.Count} đầu sách." : "Dữ liệu đã thay đổi. Chưa nhập dòng nào.";
    });

    private async Task Ledger()
    {
        Debts.ItemsSource=await shop.Debts();
        Entries.ItemsSource=await shop.Entries();
    }

    private async void Record(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        var kind=(string)((ComboBoxItem)Kind.SelectedItem).Tag;
        var id=kind=="Supplier" ? (Debts.SelectedItem as Debt)?.Id : null;
        if (!long.TryParse(Amount.Text,out long amount) || amount<=0 || string.IsNullOrWhiteSpace(Reason.Text) ||
            kind=="Supplier" && id==null) { Message.Text="Kiểm tra số tiền, phiếu nhập và nội dung."; return; }
        if (!Confirm($"Ghi {((ComboBoxItem)Kind.SelectedItem).Content} {amount:N0} đ · {Reason.Text}?")) return;
        if (payment==null || payment.Amount!=amount || payment.Kind!=kind || payment.Note!=Reason.Text || payment.ReceiptId!=id)
            payment=new MoneyRequest(Guid.NewGuid(),kind,amount,Reason.Text,id);
        var entry=await shop.Record(payment);
        InvalidateReport();
        payment=null;
        Amount.Clear();
        Reason.Clear();
        Message.Text=$"Đã ghi sổ #{entry}.";
        await Ledger();
    });

    private async void Older(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        var rows=await shop.Entries(Entries.Items.OfType<MoneyEntry>().LastOrDefault()?.Id);
        if (rows.Count>0) Entries.ItemsSource=rows; else Message.Text="Không còn bản ghi.";
    });

    private void Pick(object sender,SelectionChangedEventArgs e)
    {
        if (Staff.SelectedItem is not Assignment selected) return;
        foreach (var box in Flags.Children.OfType<CheckBox>())
            box.IsChecked=selected.Rights.HasFlag(Enum.Parse<Capability>((string)box.Tag));
    }

    private async void Grant(object sender,RoutedEventArgs e) => await Run(async () =>
    {
        if (Staff.SelectedItem is not Assignment selected) { Message.Text="Chọn nhân viên."; return; }
        var rights=Capability.None;
        foreach (var box in Flags.Children.OfType<CheckBox>().Where(b=>b.IsChecked==true))
            rights|=Enum.Parse<Capability>((string)box.Tag);
        if (!Confirm($"Cập nhật quyền của {selected.Username}?")) return;
        await shop.Grant(selected.Id,rights);
        Staff.ItemsSource=await shop.Operators();
        Message.Text="Đã cập nhật quyền.";
    });
}