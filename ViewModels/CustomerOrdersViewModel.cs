using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;
using System.Windows;

namespace Libero.ViewModels;

public record OrderCard(Purchase Order)
{
    public bool CanCancel => Order.Status == "Pending" && !Order.PaidOnline;
    public string Heading => $"Đơn #{Order.Id}    ·    {Order.OrderDate.ToUniversalTime().AddHours(7):dd/MM/yyyy HH:mm}";
    public string State => StaffOrderRow.Label(Order.Status);
    public IEnumerable<string> Timeline => Order.History.Select(step =>
        $"{step.CreatedAt.ToUniversalTime().AddHours(7):dd/MM/yyyy HH:mm}   ·   {StaffOrderRow.Label(step.Status)}" +
        (string.IsNullOrWhiteSpace(step.Reason) ? "" : $" · {step.Reason}"));
}

public partial class CustomerOrdersViewModel : BaseViewModel
{
    private readonly ShoppingService _shop;
    private List<OrderCard> orders = [];
    [ObservableProperty] private string query = "";
    [ObservableProperty] private string filter = "Tất cả";
    public string[] Filters { get; } = StaffOrderRow.StatusFilters;
    public PageSlice<OrderCard> Pager { get; } = new(8);
    partial void OnQueryChanged(string value) => Apply();
    partial void OnFilterChanged(string value) => Apply();
    private void Apply()
    {
        var key = Query.Trim().TrimStart('#');
        Pager.Reset(orders.Where(o => (Filter == Filters[0] || Filter == o.State) &&
            (o.Order.Id.ToString().Contains(key) ||
             o.Order.Items.Any(i => i.Title.Contains(key, StringComparison.OrdinalIgnoreCase)))));
    }
    [ObservableProperty] private string message = "";
    public override bool Busy => !Ready;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Busy))] private bool ready = true;

    public CustomerOrdersViewModel(ShoppingService shop)
    {
        _shop = shop;
        _ = Refresh();
    }

    [RelayCommand] private Task Refresh() => Load(null);

    [RelayCommand]
    private async Task Cancel(OrderCard card)
    {
        if (card.CanCancel && Feedback.Confirm($"Hủy đơn #{card.Order.Id}?", "Xác nhận hủy đơn"))
            await Load(card.Order.Id);
    }

    [RelayCommand]
    private async Task Reorder(OrderCard card)
    {
        if (!Ready || !Feedback.Confirm($"Thêm sách của đơn #{card.Order.Id} vào giỏ theo giá hiện tại?", "Mua lại")) return;
        Ready = false;
        try
        {
            await _shop.Reorder(card.Order.Id);
            Message = "Đã thêm sách. Mở Giỏ hàng để kiểm tra giá và đặt đơn.";
            Feedback.Show(Message);
        }
        catch (Exception ex) { Message = ShoppingService.Error(ex); }
        finally { Ready = true; }
    }

    private async Task Load(int? cancelId)
    {
        if (!Ready) return;
        Ready = false;
        try
        {
            if (cancelId.HasValue) await _shop.Cancel(cancelId.Value);
            orders = (await _shop.Orders()).Select(o => new OrderCard(o)).ToList();
            Apply();
            if (cancelId.HasValue) Feedback.Show($"Đã hủy đơn #{cancelId}.");
            Message = orders.Count == 0 ? "Bạn chưa có đơn mua." : "";
        }
        catch (Exception ex) { Message = ShoppingService.Error(ex); }
        finally { Ready = true; }
    }
}
