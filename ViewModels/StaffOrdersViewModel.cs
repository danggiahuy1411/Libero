using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;
using System.Windows;

namespace Libero.ViewModels;

public record StaffOrderRow(StaffOrder Data)
{
    public static string Label(string status) => status switch
    {
        "Pending" => "Chờ xác nhận", "Confirmed" => "Đã xác nhận", "Shipping" => "Đang giao",
        "Completed" => "Hoàn thành", "Cancelled" => "Đã hủy", _ => status
    };

    public Purchase Order => Data.Order;
    public string Status => Label(Order.Status);
    public string Heading => $"#{Order.Id}   ·   {Status}";
    public string Recipient => Order.ReceiverName ?? Data.Customer;
    public string? Next => Order.Status switch
    {
        "Pending" => "Confirmed", "Confirmed" => "Shipping", "Shipping" => "Completed", _ => null
    };
    public string Action => Next switch
    {
        "Confirmed" => "Xác nhận đơn", "Shipping" => "Bắt đầu giao",
        "Completed" => "Đã giao và thu tiền", _ => "Đã kết thúc"
    };
    public bool CanAdvance => Next != null;
    public bool CanCancel => Order.Status is "Pending" or "Confirmed";
    public IEnumerable<string> Timeline => Data.History.Select(e =>
        $"{e.CreatedAt.ToLocalTime():dd/MM/yyyy HH:mm}   ·   {Label(e.Status)}   ·   {e.Actor}" +
        (string.IsNullOrWhiteSpace(e.Reason) ? "" : $"\n{e.Reason}"));
}

public partial class StaffOrdersViewModel : StaffPage
{
    private List<StaffOrderRow> all = [];
    [ObservableProperty] private StaffOrderRow? selected;
    [ObservableProperty] private string reason = "";
    [ObservableProperty] private string query = "";
    [ObservableProperty] private string filter = "Tất cả";
    public string[] Filters { get; } = ["Tất cả", "Chờ xác nhận", "Đã xác nhận", "Đang giao", "Hoàn thành", "Đã hủy"];
    public IEnumerable<StaffOrderRow> Rows => all.Where(r => (Filter == Filters[0] || r.Status == Filter)
        && Matches(Query.TrimStart('#'), r.Recipient, r.Order.Phone, r.Order.Id.ToString(), r.Data.Customer));

    public StaffOrdersViewModel(StaffService service) : base(service) => _ = Refresh();
    partial void OnSelectedChanged(StaffOrderRow? value) => Reason = "";
    partial void OnFilterChanged(string value) => Refilter(Selected?.Order.Id);
    partial void OnQueryChanged(string value) => Refilter(Selected?.Order.Id);

    private void Refilter(int? id)
    {
        OnPropertyChanged(nameof(Rows));
        Selected = Rows.FirstOrDefault(r => r.Order.Id == id) ?? Rows.FirstOrDefault();
    }

    protected override async Task Load()
    {
        all = (await Api.Orders()).Select(o => new StaffOrderRow(o)).ToList();
        Refilter(Selected?.Order.Id);
        if (all.Count == 0) Message = "Chưa có đơn hàng.";
    }

    [RelayCommand] private Task Advance() => Process(false);
    [RelayCommand] private Task Cancel() => Process(true);

    private Task Process(bool cancel) => Run(async () =>
    {
        if (Selected is not { } row || !row.CanAdvance || (cancel && !row.CanCancel)) return;
        if (cancel && string.IsNullOrWhiteSpace(Reason))
        {
            Message = "Nhập lý do hủy đơn trước khi tiếp tục.";
            return;
        }
        var next = cancel ? "Cancelled" : row.Next!;
        var caption = cancel ? "Hủy đơn và hoàn kho" : row.Action;
        if (MessageBox.Show($"Đơn #{row.Order.Id} · {row.Recipient}\n{row.Order.TotalPrice:N0} đ\n" +
            (cancel ? Reason : caption), caption, MessageBoxButton.OKCancel,
            MessageBoxImage.Question) != MessageBoxResult.OK) return;
        await Api.Process(row.Order.Id, new Transition(row.Order.Status, next, cancel ? Reason.Trim() : null));
        await Load();
        Message = $"Đơn #{row.Order.Id} · {StaffOrderRow.Label(next)}";
    });
}
