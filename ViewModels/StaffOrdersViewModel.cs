using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;
using System.Windows;

namespace Libero.ViewModels;

public sealed class ReturnCheck(OrderLine item)
{
    public OrderLine Item { get; } = item;
    public string Quantity { get; set; } = "";
}

public record StaffOrderRow(StaffOrder Data)
{
    public static string Label(string status) => status switch
    {
        "Pending" => "Chờ xác nhận", "Confirmed" => "Đã xác nhận", "Shipping" => "Đang giao",
        "DeliveryFailed" => "Giao thất bại", "Returning" => "Đang hoàn về", "Returned" => "Đã nhận hoàn",
        "Completed" => "Hoàn thành", "Cancelled" => "Đã hủy", _ => status
    };

    public static string[] StatusFilters => ["Tất cả", "Chờ xác nhận", "Đã xác nhận", "Đang giao",
        "Giao thất bại", "Đang hoàn về", "Đã nhận hoàn", "Hoàn thành", "Đã hủy"];
    public List<ReturnCheck> Checks { get; } = Data.Order.Items.Select(i => new ReturnCheck(i)).ToList();
    public string Payment => Order.PaymentMethod=="Cash" ? $"Tiền mặt tại quầy · {Order.TotalPrice:N0} đ" :
        Order.PaymentMethod == "VNPAY"
        ? $"VNPAY · {(Order.PaidOnline ? "Đã thu" : "Chưa thu")} · {Order.TotalPrice:N0} đ · Không thu COD"
        : Order.Status switch
    {
        "Cancelled" or "Returned" or "Returning" => $"Giá trị đơn · {Order.TotalPrice:#,##0.##} đ · Không thu COD",
        "Completed" => $"Đã thu COD · {Order.TotalPrice:#,##0.##} đ",
        _ => $"COD chưa thu · {Order.TotalPrice:#,##0.##} đ"
    };
    public bool Receiving => Order.Status == "Returning";
    public string? Alternative => Order.Status switch
    {
        "Pending" or "Confirmed" => "Cancelled", "Shipping" => "DeliveryFailed",
        "DeliveryFailed" => "Returning", _ => null
    };
    public bool HasAlternative => Alternative != null;
    public string AlternativeCaption => Alternative switch
    {
        "Cancelled" => "Hủy đơn và hoàn kho", "DeliveryFailed" => "Báo giao thất bại",
        "Returning" => "Chuyển hàng về kho", _ => ""
    };
    public Purchase Order => Data.Order;
    public string Status => Label(Order.Status);
    public string Heading => $"#{Order.Id}   ·   {Status}";
    public string Recipient => Order.ReceiverName ?? Data.Customer;
    public string? Next => Order.Status switch
    {
        "Pending" => "Confirmed", "Confirmed" => "Shipping", "Shipping" => "Completed",
        "DeliveryFailed" => "Shipping", "Returning" => "Returned", _ => null
    };
    public string Action => Next switch
    {
        "Confirmed" => "Xác nhận đơn", "Shipping" => Order.Status == "DeliveryFailed" ? "Giao lại" : "Bắt đầu giao",
        "Returned" => "Xác nhận đã nhận hàng",
        "Completed" => "Đã giao và thu tiền", _ => "Đã kết thúc"
    };
    public bool CanAdvance => Next != null;
    public bool CanCancel => Order.Status is "Pending" or "Confirmed";
    public IEnumerable<string> Timeline => Data.History.Select(e =>
        $"{e.CreatedAt.ToUniversalTime().AddHours(7):dd/MM/yyyy HH:mm}   ·   {Label(e.Status)}   ·   {e.Actor}" +
        (string.IsNullOrWhiteSpace(e.Reason) ? "" : $"\n{e.Reason}"));
}

public partial class StaffOrdersViewModel : StaffPage
{
    private List<StaffOrderRow> all = [];
    [ObservableProperty] private StaffOrderRow? selected;
    [ObservableProperty] private string reason = "";
    [ObservableProperty] private string query = "";
    [ObservableProperty] private string filter = "Tất cả";
    public string[] Filters { get; } = StaffOrderRow.StatusFilters;
    public PageSlice<StaffOrderRow> Pager { get; } = new();
    public IEnumerable<StaffOrderRow> Rows => all.Where(r => (Filter == Filters[0] || r.Status == Filter)
        && Matches(Query.TrimStart('#'), r.Recipient, r.Order.Phone, r.Order.Id.ToString(), r.Data.Customer));

    public StaffOrdersViewModel(StaffService service) : base(service) => _ = Refresh();
    partial void OnSelectedChanged(StaffOrderRow? value) => Reason = "";
    partial void OnFilterChanged(string value) => Refilter(Selected?.Order.Id);
    partial void OnQueryChanged(string value) => Refilter(Selected?.Order.Id);

    private void Refilter(int? id)
    {
        Pager.Reset(Rows, Rows.FirstOrDefault(row => row.Order.Id == id), value => Selected = value);
    }

    protected override async Task Load()
    {
        all = (await Api.Orders()).Select(o => new StaffOrderRow(o)).ToList();
        Refilter(Selected?.Order.Id);
        if (all.Count == 0) Message = "Chưa có đơn hàng.";
    }

    [RelayCommand] private Task Advance() => Process(false);
    [RelayCommand] private Task Alternate() => Process(true);

    private Task Process(bool alternate) => Run(async () =>
    {
        if (Selected is not { } row) return;
        var next = alternate ? row.Alternative : row.Next;
        if (next == null) return;
        var caption = alternate ? row.AlternativeCaption : row.Action;
        var reason = alternate || row.Receiving ? Reason.Trim() : null;
        Dictionary<int, int>? sellable = null;
        string details = caption;
        if (row.Receiving)
        {
            sellable = [];
            foreach (var check in row.Checks)
            {
                if (!int.TryParse(check.Quantity, out var count) || count < 0 || count > check.Item.Quantity)
                {
                    Message = $"Nhập số lượng từ 0 đến {check.Item.Quantity} cho {check.Item.Title}.";
                    return;
                }
                sellable.Add(check.Item.BookId, count);
            }
            long received = sellable.Values.Sum(n => (long)n);
            long excluded = row.Order.Items.Sum(i => (long)i.Quantity) - received;
            details = $"Nhập lại kho bán: {received} cuốn. Loại khỏi kho bán: {excluded} cuốn.";
            if (excluded > 0 && string.IsNullOrEmpty(reason))
            {
                Message = "Ghi lý do loại sách khỏi kho bán.";
                return;
            }
        }
        if (next is "Cancelled" or "DeliveryFailed" && string.IsNullOrEmpty(reason))
        {
            Message = "Nhập lý do trước khi tiếp tục.";
            return;
        }
        if (!Feedback.Confirm($"Đơn #{row.Order.Id} · {row.Recipient}\n{row.Order.TotalPrice:#,##0.##} đ\n{details}\n{reason}", caption)) return;
        await Api.Process(row.Order.Id, new Transition(row.Order.Status, next, reason)
        {
            EventId = row.Data.History.LastOrDefault()?.Id, Sellable = sellable
        });
        await Load();
        Message = $"Đơn #{row.Order.Id} · {StaffOrderRow.Label(next)}";
    });
}
