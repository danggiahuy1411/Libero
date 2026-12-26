using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;

namespace Libero.ViewModels;

public partial class BookDetailsViewModel : ObservableObject
{
    private readonly ShoppingService shopping;

    public BookDto Book { get; }

    [ObservableProperty]
    private bool isOpen = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAddToCart))]
    [NotifyCanExecuteChangedFor(nameof(AddToCartCommand))]
    private bool isAddingToCart;

    public bool CanAddToCart => !IsAddingToCart && Book.IsActive && Book.StockQuantity > 0;

    public BookDetailsViewModel(BookDto book, ShoppingService shopping)
    {
        Book = book ?? throw new ArgumentNullException(nameof(book));
        this.shopping = shopping ?? throw new ArgumentNullException(nameof(shopping));
    }

    [RelayCommand]
    private void Close() => IsOpen = false;

    [RelayCommand(CanExecute = nameof(CanAddToCart))]
    private async Task AddToCart()
    {
        IsAddingToCart = true;
        try
        {
            await shopping.Add(Book.Id);
            Feedback.Show($"Đã thêm “{Book.Title}” vào giỏ hàng.");
            IsOpen = false;
        }
        catch (Exception ex)
        {
            Feedback.Show(ShoppingService.Error(ex));
        }
        finally
        {
            IsAddingToCart = false;
        }
    }
}
