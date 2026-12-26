using Libero.Services;
using Libero.Shared.DTOs;
using System.Windows;
using System.Windows.Controls;

namespace Libero.Views;

public partial class CommerceWindow : Window
{
    private readonly ShoppingService shop;
    private readonly bool admin;
    private readonly bool buyer;

    public CommerceWindow(ShoppingService service, string role)
    {
        InitializeComponent();
        shop = service;
        buyer = role == "Customer";
        admin = role == "Admin";
        Buyer.Visibility = buyer ? Visibility.Visible : Visibility.Collapsed;
        Operations.Visibility = Lookup.Visibility = Team.Visibility = buyer ? Visibility.Collapsed : Visibility.Visible;
        Editor.Visibility = Refund.Visibility = ModerationTab.Visibility = admin ? Visibility.Visible : Visibility.Collapsed;
        Guide.Text = buyer ? "Thanh toán trong 15 phút. Chọn số lượng đổi hoặc trả từng đầu sách trong 7 ngày kể từ khi giao thành công."
            : "Chỉ xác nhận sau khi nhận và kiểm tra đủ sách. Sách hỏng không nhập lại kho bán.";
        Prompt.Text = buyer ? "Lý do đổi trả" : "Ghi chú kiểm nhận, lý do từ chối hoặc mã chứng từ hoàn tiền";
        Heading.Text = "Dịch vụ đơn hàng";
        Loaded += Reload;
    }

    private void Manage(object sender,RoutedEventArgs e) =>
        new OperationsWindow(shop,admin) { Owner=this }.ShowDialog();

    private async Task ShowBill(int id)
    {
        try { new BillWindow(await shop.Invoice(id),false) { Owner=this }.ShowDialog(); }
        catch (Exception) { Message.Text="Chỉ xem được phiếu của đơn đã giao thành công và có quyền truy cập."; }
    }

    private async void Invoice(object sender,RoutedEventArgs e)
    {
        if (Cases.SelectedItem is ServiceCase item) await ShowBill(item.Id);
        else Message.Text="Chọn đơn đã hoàn thành.";
    }

    private async void LookupInvoice(object sender,RoutedEventArgs e)
    {
        if (int.TryParse(BillId.Text,out int id)) await ShowBill(id);
        else Message.Text="Nhập mã đơn hoàn thành.";
    }

    private async void Reload(object sender, RoutedEventArgs e) => await Run();

    private async Task Run(Func<Task>? action = null)
    {
        Form.IsEnabled = false;
        Message.Text = "";
        try
        {
            if (action != null) await action();
            Cases.ItemsSource = await shop.Cases();
            Offers.ItemsSource = await shop.Offers();
            if (buyer)
            {
                var quote = await shop.Quote();
                Heading.Text = $"{quote.Tier} · {quote.Points:N0} điểm";
            }
            if (admin) Reviews.ItemsSource = await shop.Reviews();
            Message.Text = action == null ? "Chọn một mục để thao tác." : "Đã xử lý. Tải lại để xem trạng thái mới nhất.";
        }
        catch (Exception ex) { Message.Text = ShoppingService.Error(ex); }
        finally { Form.IsEnabled = true; }
    }

    private void SelectCase(object sender, SelectionChangedEventArgs e) => Note.Clear();

    private async void Pay(object sender, RoutedEventArgs e)
    {
        if (Cases.SelectedItem is ServiceCase item) await Run(() => shop.Pay(item.Id));
        else Message.Text = "Chọn đơn VNPAY cần thanh toán.";
    }

    private async void Process(object sender, RoutedEventArgs e)
    {
        if (Cases.SelectedItem is not ServiceCase item || string.IsNullOrWhiteSpace(Note.Text))
        {
            Message.Text = "Chọn đơn và nhập ghi chú.";
            return;
        }
        var button = (Button)sender;
        var action = new CaseAction((string)button.Tag, Note.Text.Trim());
        if (buyer)
        {
            if (item.Status != "Completed" || item.State != "") { Message.Text="Chỉ gửi một yêu cầu cho đơn đã hoàn thành."; return; }
            try
            {
                var window = new BillWindow(await shop.Invoice(item.Id),true) { Owner=this };
                if (window.ShowDialog() != true) return;
                action = action with { Quantities=window.Selected };
            }
            catch (Exception ex) { Message.Text=ShoppingService.Error(ex); return; }
        }
        string selection = "";
        if (action.Action is "Good" or "Damaged")
        {
            try
            {
                var bill = await shop.Invoice(item.Id);
                var legacy = bill.Lines.All(l => l.Requested == 0);
                selection = "\n" + string.Join("\n",bill.Lines.Where(l => legacy || l.Requested > 0)
                    .Select(l => $"{l.Title} × {(legacy ? l.Qty : l.Requested)}"));
            }
            catch (Exception ex) { Message.Text=ShoppingService.Error(ex); return; }
        }
        var warning = action.Action == "Refund" ? "\nChỉ ghi nhận khoản đã chuyển bên ngoài Libero." : "";
        if (MessageBox.Show(this, $"{button.Content} · #{item.Id} · {(item.Refund > 0 ? $"Hoàn {item.Refund:N0} đ" : $"Giá trị đơn {item.Total:N0} đ")}?{selection}{warning}", "Xác nhận",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            await Run(() => shop.Process(item.Id, action));
    }

    private void SelectOffer(object sender, SelectionChangedEventArgs e)
    {
        if (Offers.SelectedItem is not Promotion offer) return;
        Scope.SelectedIndex = offer.BookId != null ? 1 : offer.CategoryId != null ? 2 : 0;
        TargetId.Text = (offer.BookId ?? offer.CategoryId)?.ToString() ?? "";
        Code.Text = offer.Code;
        Percent.Text = offer.Percent.ToString();
        Minimum.Text = offer.Minimum.ToString();
        Active.IsChecked = offer.Active;
        Ends.SelectedDate = offer.EndsUtc.AddHours(7).AddTicks(-1).Date;
    }

    private async void Save(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(Percent.Text, out int percent) || percent is < 1 or > 90 ||
            !int.TryParse(Minimum.Text, out int minimum) || minimum < 0 || Ends.SelectedDate is not DateTime date ||
            date.Date == DateTime.MaxValue.Date)
        {
            Message.Text = "Nhập mức giảm 1–90%, giá trị đơn tối thiểu và ngày hết hạn.";
            return;
        }
        int.TryParse(TargetId.Text,out var target);
        if (Scope.SelectedIndex != 0 && target <= 0) { Message.Text="Nhập mã sách hoặc danh mục."; return; }
        await Run(() => shop.Save(new Promotion { BookId=Scope.SelectedIndex == 1 ? target : null,
            CategoryId=Scope.SelectedIndex == 2 ? target : null, Code = Code.Text.Trim(), Percent = percent, Minimum = minimum,
            Active = Active.IsChecked == true, EndsUtc = DateTime.SpecifyKind(date.Date.AddHours(17), DateTimeKind.Utc) }));
    }

    private async void Moderate(object sender, RoutedEventArgs e)
    {
        if (Reviews.SelectedItem is Moderation review) await Run(() => shop.Moderate(review));
        else Message.Text = "Chọn đánh giá cần kiểm duyệt.";
    }
}