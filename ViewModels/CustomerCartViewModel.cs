using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;
using Libero.Shared.Models;
using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;

namespace Libero.ViewModels;

public partial class CartItemModel : ObservableObject
{
    [ObservableProperty]
    private BookDto _book;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Subtotal))]
    private int _quantity;

    public decimal Subtotal => Book.Price * Quantity;

    public CartItemModel(BookDto book, int quantity = 1)
    {
        _book = book;
        _quantity = Math.Max(1, quantity);
    }

    partial void OnQuantityChanged(int value)
    {
        if (value < 1)
        {
            Quantity = 1;
        }
    }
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
        if (book is null || quantity <= 0)
        {
            return;
        }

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

    [RelayCommand]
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

    [RelayCommand]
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
        if (oldValue is not null)
        {
            oldValue.CollectionChanged -= OnCartItemsCollectionChanged;
            foreach (var item in oldValue)
            {
                item.PropertyChanged -= OnItemPropertyChanged;
            }
        }
    }

    partial void OnCartItemsChanged(ObservableCollection<CartItemModel> value)
    {
        value.CollectionChanged += OnCartItemsCollectionChanged;
        foreach (var item in value)
        {
            item.PropertyChanged += OnItemPropertyChanged;
        }
        RecalculateSummary();
    }

    private void OnCartItemsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (CartItemModel item in e.OldItems)
            {
                item.PropertyChanged -= OnItemPropertyChanged;
            }
        }

        if (e.NewItems is not null)
        {
            foreach (CartItemModel item in e.NewItems)
            {
                item.PropertyChanged += OnItemPropertyChanged;
            }
        }

        RecalculateSummary();
    }

    private void OnItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(CartItemModel.Quantity) or nameof(CartItemModel.Subtotal))
        {
            RecalculateSummary();
        }
    }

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
