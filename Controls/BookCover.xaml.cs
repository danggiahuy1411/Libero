using Libero.Shared.DTOs;
using System.Windows.Controls;
using System.Windows.Media;

namespace Libero.Controls;

public partial class BookCover : UserControl
{
    private static readonly Brush[] ColorsForBooks =
    [
        Brushes.DarkSlateGray, Brushes.MidnightBlue, Brushes.Maroon, Brushes.DarkOliveGreen,
        Brushes.Indigo, Brushes.SaddleBrown, Brushes.DarkSlateBlue, Brushes.DarkCyan
    ];

    public BookCover()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is not BookDto book) return;
            Paper.Background = ColorsForBooks[book.Id % ColorsForBooks.Length];
            Canvas.SetLeft(Sun, 22 + (book.Id * 29L % 67));
        };
    }
}
