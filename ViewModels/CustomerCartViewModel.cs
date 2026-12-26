using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;
using System.ComponentModel.DataAnnotations;
using System.Windows;
using Libero.Shared.Models;
using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;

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

    public decimal TotalPrice => CartItems.Sum(i => i.Subtotal);
    public int TotalQuantity => CartItems.Sum(i => i.Quantity);
    public bool CanCheckout => CartItems.Count > 0 &&
        CartItems.All(i => i.Book.IsActive && i.Quantity <= i.Book.StockQuantity);

    public CustomerCartViewModel(ShoppingService shop, IUserSessionService session)
    {
        _shop = shop;
        _session = session;
        _token = session.Token;
        receiverName = session.UserName;
        phone = session.PhoneNumber;
        address = session.Address;
        _ = Reload();
    }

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
}

public partial class CustomerCartViewModel : BaseViewModel
{
    private readonly ICartApiService _cartService;
    private readonly IUserSessionService _userSession;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TotalQuantity))]
    [NotifyPropertyChangedFor(nameof(TotalPrice))]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private ObservableCollection<CartItemModel> _cartItems = [];

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    public int TotalQuantity => CartItems.Sum(x => x.Quantity);

    public decimal TotalPrice => CartItems.Sum(x => x.Subtotal);

    public bool IsEmpty => CartItems.Count == 0;

    public CustomerCartViewModel(ICartApiService cartService, IUserSessionService userSession)
    {
        _cartService = cartService;
        _userSession = userSession;
        CartItems.CollectionChanged += OnCartItemsCollectionChanged;
    }

    public async Task LoadCartAsync()
    {
        ErrorMessage = string.Empty;
        try
        {
            var items = await _cartService.GetCartItemsAsync(GetUserId());
            CartItems = new ObservableCollection<CartItemModel>(
                items.Select(item => new CartItemModel(item.Book, item.Quantity)));
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Không thể tải giỏ hàng từ cơ sở dữ liệu. Chi tiết: {ex.Message}";
        }
    }

    public async Task AddBookAsync(BookDto book, int quantity = 1)
    {
        try
        {
            if (_token != _session.Token) return;
            CartItems = await _shop.Cart();
            Message = CartItems.Count == 0 ? "Giỏ hàng đang trống." :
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

        ErrorMessage = string.Empty;
        await _cartService.AddItemAsync(GetUserId(), book.Id, quantity);

        var existing = CartItems.FirstOrDefault(x => x.Book.Id == book.Id);
        if (existing is not null)
        {
            existing.Quantity += quantity;
        }
        else
        {
            CartItems.Add(new CartItemModel(book, quantity));
        }
    }

    [RelayCommand]
    private async Task IncreaseQuantity(CartItemModel? item)
    {
        if (item is null)
        {
            return;
        }

        ErrorMessage = string.Empty;
        try
        {
            await _cartService.UpdateItemAsync(GetUserId(), item.Book.Id, item.Quantity + 1);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Không thể cập nhật số lượng trong cơ sở dữ liệu. Chi tiết: {ex.Message}";
            return;
        }

        item.Quantity++;
    }

    [RelayCommand] private Task Refresh() => Run(Reload);
    [RelayCommand] private Task IncreaseQuantity(CartLine line) => Update(() => _shop.Set(line.Book.Id, line.Quantity + 1));
    [RelayCommand]
    private Task DecreaseQuantity(CartLine line)
    {
        // If stock fell while the book was in the cart, jump to the largest valid quantity.
        var next = line.Book.IsActive ? Math.Clamp(line.Book.StockQuantity, 0, line.Quantity - 1) : 0;
        return Update(() => _shop.Set(line.Book.Id, next));
    private async Task DecreaseQuantity(CartItemModel? item)
    {
        if (item is null)
        {
            return;
        }

        ErrorMessage = string.Empty;
        try
        {
            if (item.Quantity > 1)
            {
                await _cartService.UpdateItemAsync(GetUserId(), item.Book.Id, item.Quantity - 1);
            }
            else
            {
                await _cartService.RemoveItemAsync(GetUserId(), item.Book.Id);
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Không thể cập nhật giỏ hàng trong cơ sở dữ liệu. Chi tiết: {ex.Message}";
            return;
        }

        if (item.Quantity > 1)
        {
            item.Quantity--;
        }
        else
        {
            CartItems.Remove(item);
        }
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
    private async Task RemoveItem(CartItemModel? item)
    {
        if (item is null)
        {
            return;
        }

        ErrorMessage = string.Empty;
        try
        {
            await _cartService.RemoveItemAsync(GetUserId(), item.Book.Id);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Không thể xóa sách khỏi giỏ hàng trong cơ sở dữ liệu. Chi tiết: {ex.Message}";
            return;
        }

        CartItems.Remove(item);
    }

    [RelayCommand]
    private async Task ClearCart()
    {
        ErrorMessage = string.Empty;
        try
        {
            await _cartService.ClearCartAsync(GetUserId());
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Không thể xóa giỏ hàng trong cơ sở dữ liệu. Chi tiết: {ex.Message}";
            return;
        }

        CartItems.Clear();
    }

    [RelayCommand]
    private void Checkout()
    {
        if (IsEmpty)
        {
            return;
        }
    }

    partial void OnCartItemsChanging(ObservableCollection<CartItemModel>? oldValue, ObservableCollection<CartItemModel> newValue)
    {
        if (!CanCheckout) return;
        var request = new CheckoutRequest
        {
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

        var summary = $"{request.ReceiverName} · {request.Phone}\n{request.ShippingAddress}\n\n" +
            $"{TotalQuantity} cuốn · Thanh toán khi nhận hàng: {TotalPrice:N0} đ";
        if (!Feedback.Confirm(summary, "Xác nhận đặt hàng")) return;
        var id = await _shop.Checkout(request);
        CartItems = [];
        Note = "";
        Message = $"Đã đặt đơn #{id}. Xem trạng thái trong mục Đơn mua.";
        if (_session.Token == _token) Feedback.Show(Message);
    });
    private void RecalculateSummary()
    {
        OnPropertyChanged(nameof(TotalQuantity));
        OnPropertyChanged(nameof(TotalPrice));
        OnPropertyChanged(nameof(IsEmpty));
    }

    private int GetUserId()
    {
        if (_userSession.UserId <= 0)
        {
            throw new InvalidOperationException("Vui lòng đăng nhập trước khi sử dụng giỏ hàng.");
        }

        return _userSession.UserId;
    }
}
