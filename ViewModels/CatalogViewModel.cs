using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;
using Libero.Views;
using System.Windows;

namespace Libero.ViewModels;

public abstract partial class CatalogViewModel(ShoppingService shopping) : BaseViewModel
{
    [RelayCommand]
    private async Task Details(BookDto book)
    {
        try
        {
            var details = await shopping.Book(book.Id);
            var dialog = new BookDetailsWindow { Owner = Application.Current.MainWindow, DataContext = details };
            if (dialog.ShowDialog() == true) await AddToCart(details);
        }
        catch (Exception ex) { MessageBox.Show(ShoppingService.Error(ex), "Libero"); }
    }

    [RelayCommand]
    private async Task AddToCart(BookDto book)
    {
        try
        {
            await shopping.Add(book.Id);
            MessageBox.Show($"Đã thêm “{book.Title}” vào giỏ hàng.", "Libero");
        }
        catch (Exception ex) { MessageBox.Show(ShoppingService.Error(ex), "Giỏ hàng"); }
    }
}
