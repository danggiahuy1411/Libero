using Libero.Shared.DTOs;
using System.Windows;

namespace Libero.Views;

public partial class BookDetailsWindow : Window
{
    public BookDetailsWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => Buy.IsEnabled = DataContext is BookDto { StockQuantity: > 0 };
    }

    private void Add(object sender, RoutedEventArgs e) => DialogResult = true;
}
