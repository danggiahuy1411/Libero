using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;
using System.Windows;

namespace Libero.ViewModels;

public record OrderCard(Purchase Order)
{
    public bool CanCancel => Order.Status == "Pending";
    public string Heading => $"Đơn #{Order.Id}    ·    {Order.OrderDate.ToLocalTime():dd/MM/yyyy HH:mm}";
    public string State => Order.Status switch
    {
        "Pending" => "Chờ xác nhận",
        "Confirmed" => "Đã xác nhận",
        "Shipping" => "Đang giao",
        "Completed" => "Hoàn thành",
        "Cancelled" => "Đã hủy",
        _ => Order.Status
    };
}

public partial class CustomerOrdersViewModel : BaseViewModel
{
    private readonly ShoppingService _shop;
    [ObservableProperty] private List<OrderCard> orders = [];
    [ObservableProperty] private string message = "";
    [ObservableProperty] private bool ready = true;

    public CustomerOrdersViewModel(ShoppingService shop)
    {
        _shop = shop;
        _ = Refresh();
    }

    [RelayCommand] private Task Refresh() => Load(null);

    [RelayCommand]
    private async Task Cancel(OrderCard card)
    {
        if (card.CanCancel && MessageBox.Show($"Hủy đơn #{card.Order.Id}?", "Xác nhận hủy đơn",
            MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            await Load(card.Order.Id);
    }

    private async Task Load(int? cancelId)
    {
        if (!Ready) return;
        Ready = false;
        try
        {
            if (cancelId.HasValue) await _shop.Cancel(cancelId.Value);
            Orders = (await _shop.Orders()).Select(o => new OrderCard(o)).ToList();
            Message = Orders.Count == 0 ? "Bạn chưa có đơn mua." : "";
        }
        catch (Exception ex) { Message = ShoppingService.Error(ex); }
        finally { Ready = true; }
    }
}
