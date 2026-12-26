using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;
using System.ComponentModel.DataAnnotations;
using System.Windows;

namespace Libero.ViewModels;

public partial class CustomerCartViewModel : BaseViewModel
{
    private readonly ShoppingService _shop;
    private readonly IUserSessionService _session;
    private readonly string? _token;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TotalPrice), nameof(TotalQuantity), nameof(CanCheckout))]
    private List<CartLine> cartItems = [];

    public override bool Busy => !Ready;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Busy))] private bool ready;
    [ObservableProperty] private string message = "";
    [ObservableProperty] private string receiverName;
    [ObservableProperty] private string phone;
    [ObservableProperty] private string address;
    [ObservableProperty] private string note = "";

    [ObservableProperty] private string coupon = "";
    [ObservableProperty] private bool express;
    [ObservableProperty] private bool online;

    public decimal TotalPrice => CartItems.Sum(i => i.Subtotal);
    public int TotalQuantity => CartItems.Sum(i => i.Quantity);
    public bool CanCheckout => CartItems.Count > 0 &&
        CartItems.All(i => i.Book.IsActive && ShopRules.IsWholeVnd(i.Book.Price) && i.Quantity <= i.Book.StockQuantity);

    public CustomerCartViewModel(ShoppingService shop, IUserSessionService session)
    {
        _shop = shop;
        _session = session;
        _token = session.Token;
        receiverName = session.UserName;
        phone = session.PhoneNumber;
        address = session.Address;
        _ = Initialize();
    }

    [ObservableProperty] private List<SavedAddress> addresses = [];
    [ObservableProperty] private SavedAddress? selectedAddress;
    [ObservableProperty] private bool makeDefault;

    partial void OnSelectedAddressChanged(SavedAddress? value)
    {
        MakeDefault = value?.IsDefault == true;
        if (value == null) return;
        ReceiverName = value.Receiver;
        Phone = value.Phone;
        Address = value.Address;
    }

    private async Task Initialize()
    {
        try
        {
            Addresses = await _shop.Addresses();
            SelectedAddress = Addresses.FirstOrDefault(a => a.IsDefault);
        }
        catch (Exception) { Feedback.Show("Không tải được sổ địa chỉ. Bạn vẫn có thể nhập địa chỉ giao hàng."); }
        await Reload();
    }

    [RelayCommand] private Task AddAddress() => Save(null);
    [RelayCommand] private Task EditAddress() => SelectedAddress == null ? Task.CompletedTask : Save(SelectedAddress.Id);

    private Task Save(int? id) => Run(async () =>
    {
        var input = new AddressInput(ReceiverName.Trim(), Phone.Trim(), Address.Trim(), MakeDefault);
        if (!Validator.TryValidateObject(input, new ValidationContext(input), [], true))
        {
            Message = "Kiểm tra người nhận, địa chỉ và số điện thoại.";
            return;
        }
        if (id != null && !Feedback.Confirm("Ghi đè địa chỉ đang chọn?", "Cập nhật địa chỉ")) return;
        int savedId = await _shop.SaveAddress(id, input);
        if (_token != _session.Token) return;
        Addresses = await _shop.Addresses();
        SelectedAddress = Addresses.Find(a => a.Id == savedId);
        Message = "Đã lưu địa chỉ.";
    });

    [RelayCommand] private Task DeleteAddress() => Run(async () =>
    {
        if (SelectedAddress == null || !Feedback.Confirm("Xóa địa chỉ đang chọn?", "Sổ địa chỉ")) return;
        await _shop.DeleteAddress(SelectedAddress.Id);
        if (_token != _session.Token) return;
        Addresses = await _shop.Addresses();
        SelectedAddress = Addresses.FirstOrDefault();
        if (SelectedAddress == null)
        {
            ReceiverName = _session.UserName;
            Phone = _session.PhoneNumber;
            Address = _session.Address;
        }
        Message = "Đã xóa địa chỉ.";
    });

    private async Task Run(Func<Task> action)
    {
        if (!Ready || _token != _session.Token) return;
        Ready = false;
        Message = "";
        try { await action(); }
        catch (Exception ex) { Message = ShoppingService.Error(ex); }
        finally { Ready = true; }
    }

    private async Task Reload()
    {
        try
        {
            if (_token != _session.Token) return;
            CartItems = await _shop.Cart();
            Message = CartItems.Count == 0 ? "Giỏ hàng đang trống." :
                CartItems.Any(i => !ShopRules.IsWholeVnd(i.Book.Price)) ? "Giá sách đang chờ cập nhật." :
                CanCheckout ? "" : "Có sách ngừng bán hoặc không đủ tồn kho. Hãy giảm số lượng hoặc xóa sách.";
        }
        catch (Exception ex)
        {
            CartItems = [];
            Message = ShoppingService.Error(ex);
        }
        finally { Ready = true; }
    }

    private Task Update(Func<Task> change) => Run(async () =>
    {
        await change();
        await Reload();
    });

    [RelayCommand] private Task Refresh() => Run(Reload);
    [RelayCommand] private Task IncreaseQuantity(CartLine line) => Update(() => _shop.Set(line.Book.Id, line.Quantity + 1));
    [RelayCommand]
    private Task DecreaseQuantity(CartLine line)
    {
        // If stock fell while the book was in the cart, jump to the largest valid quantity.
        var next = line.Book.IsActive ? Math.Clamp(line.Book.StockQuantity, 0, line.Quantity - 1) : 0;
        return Update(() => _shop.Set(line.Book.Id, next));
    }
    [RelayCommand] private Task RemoveItem(CartLine line) => Update(() => _shop.Remove(line.Book.Id));

    [RelayCommand]
    private async Task ClearCart()
    {
        if (CartItems.Count > 0 && Feedback.Confirm("Xóa tất cả sách khỏi giỏ?", "Giỏ hàng"))
            await Update(_shop.Clear);
    }

    [RelayCommand]
    private Task Checkout() => Run(async () =>
    {
        if (!CanCheckout) return;
        var request = new CheckoutRequest
        {
            Coupon = string.IsNullOrWhiteSpace(Coupon) ? null : Coupon.Trim().ToUpperInvariant(),
            Express = Express, Online = Online,
            ReceiverName = ReceiverName.Trim(),
            ShippingAddress = Address.Trim(),
            Phone = Phone.Trim().Replace(" ", ""),
            Note = Note.Trim(),
            Items = CartItems.Select(i => new QuoteLine(i.Book.Id, i.Quantity, i.Book.Price)).ToList()
        };
        if (!Validator.TryValidateObject(request, new ValidationContext(request), new List<ValidationResult>(), true))
        {
            Message = "Nhập người nhận, địa chỉ và số điện thoại từ 9 đến 15 chữ số.";
            return;
        }

        var price = await _shop.Quote(request.Coupon, request.Express);
        request.ExpectedTotal = price.Total;
        var summary = $"{request.ReceiverName} · {request.Phone}\n{request.ShippingAddress}\n\n" +
            $"{TotalQuantity} cuốn · {(request.Online ? "VNPAY" : "COD")} · {(request.Express ? "Giao nhanh" : "Giao chuẩn")}\n{price}";
        if (!Feedback.Confirm(summary, "Xác nhận đặt hàng")) return;
        var id = await _shop.Checkout(request);
        CartItems = [];
        Coupon = Note = "";
        if (request.Online)
        {
            Message = $"Đơn #{id} đã tạo. Mở Dịch vụ để thanh toán trong 15 phút.";
            if (_session.Token == _token) await _shop.Pay(id);
            return;
        }
        Message = $"Đã đặt đơn #{id}. Xem trạng thái trong mục Đơn mua.";
        if (_session.Token == _token) Feedback.Show(Message);
    });
}
