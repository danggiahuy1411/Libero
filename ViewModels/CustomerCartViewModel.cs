using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Shared.DTOs;
using Libero.Shared.Models;
using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;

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
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TotalQuantity))]
    [NotifyPropertyChangedFor(nameof(TotalPrice))]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private ObservableCollection<CartItemModel> _cartItems = [];

    public int TotalQuantity => CartItems.Sum(x => x.Quantity);

    public decimal TotalPrice => CartItems.Sum(x => x.Subtotal);

    public bool IsEmpty => CartItems.Count == 0;

    public CustomerCartViewModel()
    {
        CartItems.CollectionChanged += OnCartItemsCollectionChanged;
    }

    public void AddBook(BookDto book, int quantity = 1)
    {
        if (book is null || quantity <= 0)
        {
            return;
        }

        var existing = CartItems.FirstOrDefault(x => x.Book.Id == book.Id);
        if (existing is not null)
        {
            existing.Quantity += quantity;
            RecalculateSummary();
            return;
        }

        CartItems.Add(new CartItemModel(book, quantity));
    }

    [RelayCommand]
    private void IncreaseQuantity(CartItemModel? item)
    {
        if (item is null)
        {
            return;
        }

        item.Quantity++;
        RecalculateSummary();
    }

    [RelayCommand]
    private void DecreaseQuantity(CartItemModel? item)
    {
        if (item is null)
        {
            return;
        }

        if (item.Quantity > 1)
        {
            item.Quantity--;
            RecalculateSummary();
            return;
        }

        CartItems.Remove(item);
    }

    [RelayCommand]
    private void RemoveItem(CartItemModel? item)
    {
        if (item is null)
        {
            return;
        }

        CartItems.Remove(item);
    }

    [RelayCommand]
    private void ClearCart()
    {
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
}
