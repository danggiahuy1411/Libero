using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;
using System.Collections.ObjectModel;

namespace Libero.ViewModels;

public partial class BookDetailsViewModel : ObservableObject
{
    private readonly ShoppingService shopping;
    private readonly Func<BookDto, Task>? onOpenRelated;
    private readonly Func<Task>? onReviewed;

    public BookDto Book { get; }
    public List<BookDto> RelatedBooks { get; }
    public ObservableCollection<ReaderReview> Reviews { get; }
    public int[] StarChoices { get; } = [1, 2, 3, 4, 5];

    [ObservableProperty] private bool isOpen = true;
    [ObservableProperty] private bool canReview;
    [ObservableProperty] private int selectedStars = 5;
    [ObservableProperty] private string reviewComment = "";
    [ObservableProperty] private string reviewSummary = "";
    [ObservableProperty] private string reviewResult = "";
    [ObservableProperty] private bool isSubmittingReview;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAddToCart))]
    [NotifyCanExecuteChangedFor(nameof(AddToCartCommand))]
    private bool isAddingToCart;

    public bool HasRelated => RelatedBooks.Count > 0;
    public bool CanAddToCart => !IsAddingToCart && Book.IsActive && Book.StockQuantity > 0;

    public BookDetailsViewModel(
        BookDto book,
        ShoppingService shopping,
        BookExtras? extras = null,
        List<BookDto>? related = null,
        Func<BookDto, Task>? onOpenRelated = null,
        Func<Task>? onReviewed = null)
    {
        Book = book ?? throw new ArgumentNullException(nameof(book));
        this.shopping = shopping ?? throw new ArgumentNullException(nameof(shopping));
        this.onOpenRelated = onOpenRelated;
        this.onReviewed = onReviewed;

        RelatedBooks = related ?? [];
        Reviews = new ObservableCollection<ReaderReview>(extras?.Reviews ?? []);
        CanReview = extras?.CanReview ?? false;
        ReviewSummary = Reviews.Count == 0
            ? "Chưa có đánh giá."
            : $"{Reviews.Count} đánh giá gần nhất";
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

    [RelayCommand]
    private async Task SubmitReview()
    {
        var text = ReviewComment.Trim();
        if (text.Length == 0)
        {
            ReviewResult = "Vui lòng nhập nhận xét.";
            return;
        }

        IsSubmittingReview = true;
        try
        {
            await shopping.Review(Book.Id, new ReviewInput(SelectedStars, text));
            CanReview = false;
            ReviewSummary = "Cảm ơn bạn đã đánh giá!";
            ReviewResult = $"{new string('★', SelectedStars)}  {text}";
            ReviewComment = "";
            if (onReviewed != null) await onReviewed();
        }
        catch (Exception ex)
        {
            ReviewResult = ShoppingService.Error(ex);
        }
        finally
        {
            IsSubmittingReview = false;
        }
    }

    [RelayCommand]
    private async Task OpenRelated(BookDto? book)
    {
        if (book != null && onOpenRelated != null)
            await onOpenRelated(book);
    }
}