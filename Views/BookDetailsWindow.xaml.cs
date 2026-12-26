using Libero.Shared.DTOs;
using System.Windows;
using Libero.Services;
using System.Linq;
using System.Collections.Generic;
using System;

namespace Libero.Views;

public partial class BookDetailsWindow : Window
{
    public BookDetailsWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => Buy.IsEnabled = DataContext is BookDto { StockQuantity: > 0 };
    }

    private ShoppingService? shopping;
    public BookDto? NextBook { get; private set; }
    public bool Reviewed { get; private set; }

    public void Configure(ShoppingService service, BookExtras extras, List<BookDto> catalog)
    {
        shopping = service;
        Stars.ItemsSource = Enumerable.Range(1, 5).Select(i => $"{i} sao");
        Stars.SelectedIndex = 4;
        ReviewForm.Visibility = extras.CanReview ? Visibility.Visible : Visibility.Collapsed;
        Reviews.ItemsSource = extras.Reviews;
        Summary.Text = extras.Reviews.Count == 0 ? "Chưa có đánh giá." : $"{extras.Reviews.Count} đánh giá gần nhất";
        Related.ItemsSource = catalog.Where(b => extras.Related.Contains(b.Id)).ToList();
        if (Related.HasItems) Recommendations.Visibility = Visibility.Visible;
    }

    private void OpenRelated(object sender, RoutedEventArgs e)
    {
        NextBook = (BookDto)((FrameworkElement)sender).DataContext;
        Close();
    }

    private async void Post(object sender, RoutedEventArgs e)
    {
        if (shopping == null || DataContext is not BookDto book) return;
        var input = new ReviewInput(Stars.SelectedIndex + 1, Comment.Text.Trim());
        if (input.Comment.Length == 0) { Result.Text = "Vui lòng nhập nhận xét."; return; }
        Submit.IsEnabled = Buy.IsEnabled = Related.IsEnabled = false;
        try
        {
            await shopping.Review(book.Id, input);
            Reviewed = true;
            ReviewForm.Visibility = Visibility.Collapsed;
            Summary.Text = "Cảm ơn bạn đã đánh giá!";
            Result.Text = $"{new string('★', input.Stars)}  {input.Comment}";
        }
        catch (Exception ex) { Result.Text = ShoppingService.Error(ex); }
        finally
        {
            Submit.IsEnabled = Related.IsEnabled = true;
            Buy.IsEnabled = book.StockQuantity > 0;
        }
    }

    private void Add(object sender, RoutedEventArgs e) => DialogResult = true;
}
