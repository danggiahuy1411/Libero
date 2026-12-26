using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;
using Libero.Views;
using System.Globalization;
using System.Text;
using System.Windows;

namespace Libero.ViewModels;

public abstract partial class CatalogViewModel : BaseViewModel
{
    private readonly IBookApiService service;
    private readonly ShoppingService shopping;
    private List<BookDto> all = [];
    private List<BookDto> matches = [];
    private const int PageSize = 12;
    private int page;
    private bool remote;
    private int total;
    private int Count => remote ? total : matches.Count;
    private CancellationTokenSource? pending;
    public bool Home { get; }
    public string[] Fields { get; } = ["Tất cả", "Tên sách", "Tác giả", "Nhà xuất bản", "Danh mục", "Thể loại"];
    public string[] Sorts { get; } = ["Mới nhất", "Bán chạy", "Giá tăng dần", "Giá giảm dần", "Tên A–Z"];
    public string[] Prices { get; } = ["Mọi mức giá", "Dưới 100.000 đ", "100.000–200.000 đ", "Trên 200.000 đ"];
    [ObservableProperty] private string field = "Tất cả";
    [ObservableProperty] private string searchKeyword = "";
    [ObservableProperty] private string sort = "Mới nhất";
    [ObservableProperty] private string price = "Mọi mức giá";
    [ObservableProperty] private bool available;
    [ObservableProperty] private bool favoritesOnly;
    partial void OnFavoritesOnlyChanged(bool value) => Filter();
    [ObservableProperty] private List<BookDto> books = [];
    [ObservableProperty] private string message = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Busy))] private bool loading;
    public override bool Busy => Loading;
    public string Range => Count == 0 ? "0 đầu sách" :
        $"{page * PageSize + 1}–{page * PageSize + Books.Count} / {Count} đầu sách";
    public bool Multiple => Count > PageSize;
    public bool CanBack => page > 0;
    public bool CanNext => (page + 1) * PageSize < Count;
    public string Section => FavoritesOnly ? "Sách yêu thích" : Sort == "Bán chạy" ? "Sách bán chạy" :
        Home && string.IsNullOrWhiteSpace(SearchKeyword) && Sort == "Mới nhất" ? "Sách mới" : "Kết quả";

    protected CatalogViewModel(IBookApiService service, ShoppingService shopping, bool home)
    {
        this.service = service;
        this.shopping = shopping;
        Home = home;
        _ = LoadBooksAsync();
    }

    [RelayCommand]
    public async Task LoadBooksAsync()
    {
        if (Loading) return;
        pending?.Cancel();
        Loading = true;
        try
        {
            all = await service.GetAllBooksAsync();
            remote = all.Count == 240;
            if (remote) await Request(0);
            else Filter();
        }
        catch (Exception)
        {
            Message = "Không tải được sách. Kiểm tra kết nối rồi chọn Tải lại.";
        }
        finally { Loading = false; }
    }

    partial void OnSearchKeywordChanged(string value) => Filter();
    partial void OnFieldChanged(string value) => Filter();
    partial void OnPriceChanged(string value) => Filter();
    partial void OnAvailableChanged(bool value) => Filter();
    partial void OnSortChanged(string value) => Filter();

    private static string Fold(string s) => new string(s.ToLowerInvariant().Replace('đ', 'd')
        .Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());

    private async Task Request(int index)
    {
        pending?.Cancel();
        using var request = new CancellationTokenSource();
        pending = request;
        try
        {
            if (SearchKeyword.Length > 0) await Task.Delay(180,request.Token);
            string query = $"q={Uri.EscapeDataString(SearchKeyword)}&field={Array.IndexOf(Fields,Field)}" +
                $"&sort={Array.IndexOf(Sorts,Sort)}&price={Array.IndexOf(Prices,Price)}&available={Available}" +
                $"&favorites={FavoritesOnly}&home={Home}&page={index}";
            var response = await service.Search(query,request.Token);
            if (request.IsCancellationRequested) return;
            total = response.Total;
            all = response.Books;
            Display(index);
            Message = total == 0 ? "Không tìm thấy sách." : "";
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception) { Message = "Không tải được trang sách. Vui lòng tải lại."; }
        finally { if (pending == request) pending = null; }
    }

    private void Filter()
    {
        if (remote) { _ = Request(0); return; }
        var keyword = Fold(SearchKeyword.Trim());
        var query = all.Where(b => (!FavoritesOnly || b.IsFavorite) && (!Available || b.StockQuantity > 0) && Price switch
        {
            "Dưới 100.000 đ" => b.Price < 100000,
            "100.000–200.000 đ" => b.Price is >= 100000 and <= 200000,
            "Trên 200.000 đ" => b.Price > 200000,
            _ => true
        });
        if (keyword.Length > 0)
            query = query.Where(b => Fold(Field switch
            {
                "Tên sách" => b.Title, "Tác giả" => b.Author, "Nhà xuất bản" => b.Publisher,
                "Danh mục" => b.Category, "Thể loại" => b.GenreText,
                _ => $"{b.Title} {b.Author} {b.Publisher} {b.Category} {b.GenreText}"
            }).Contains(keyword));
        query = Sort switch
        {
            "Bán chạy" => query.Where(b => b.Sold > 0).OrderByDescending(b => b.Sold).ThenByDescending(b => b.Id),
            "Giá tăng dần" => query.OrderBy(b => b.Price),
            "Giá giảm dần" => query.OrderByDescending(b => b.Price),
            "Tên A–Z" => query.OrderBy(b => b.Title),
            _ => query.OrderByDescending(b => b.CreatedAt).ThenByDescending(b => b.Id)
        };
        matches = (Home && !FavoritesOnly && keyword.Length == 0 ? query.Take(10) : query).ToList();
        Message = Count == 0 ? "Không tìm thấy sách. Hãy thử từ khóa khác hoặc bỏ bộ lọc." : "";
        Display(0);
    }

    private void Display(int index)
    {
        page = index;
        Books = remote ? all : matches.Skip(page * PageSize).Take(PageSize).ToList();
        foreach (var key in new[] { nameof(Range), nameof(Multiple), nameof(CanBack), nameof(CanNext), nameof(Section) })
            OnPropertyChanged(key);
    }

    private void Navigate(int index)
    {
        if (remote) _ = Request(index);
        else Display(index);
    }

    [RelayCommand] private void Back() { if (CanBack) Navigate(page-1); }
    [RelayCommand] private void Next() { if (CanNext) Navigate(page+1); }
    [RelayCommand]
    private void Reset()
    {
        Field = Fields[0];
        Price = Prices[0];
        Sort = Sorts[0];
        Available = false;
        FavoritesOnly = false;
        SearchKeyword = "";
        Filter();
    }
    [RelayCommand]
    private async Task Details(BookDto book)
    {
        try
        {
            while (true)
            {
                var details = await shopping.Book(book.Id);
                var extras = await shopping.Extras(book.Id);
                var dialog = new BookDetailsWindow { Owner = Application.Current.MainWindow, DataContext = details };
                var related = all.Where(b => extras.Related.Contains(b.Id)).ToList();
                foreach (var id in extras.Related.Except(related.Select(b => b.Id)).ToList())
                    related.Add(await shopping.Book(id));
                dialog.Configure(shopping, extras, related);
                bool buy = dialog.ShowDialog() == true;
                if (dialog.Reviewed) await LoadBooksAsync();
                if (buy) await AddToCart(details);
                if (dialog.NextBook == null) break;
                book = dialog.NextBook;
            }
        }
        catch (Exception ex) { Feedback.Show(ShoppingService.Error(ex)); }
    }

    [RelayCommand]
    private async Task Favorite(BookDto book)
    {
        try
        {
            await shopping.Favorite(book.Id, !book.IsFavorite);
            book.IsFavorite = !book.IsFavorite;
            Feedback.Show(book.IsFavorite ? "Đã lưu vào sách yêu thích." : "Đã bỏ yêu thích.");
            Filter();
        }
        catch (Exception ex) { Feedback.Show(ShoppingService.Error(ex)); }
    }

    [RelayCommand]
    private async Task AddToCart(BookDto book)
    {
        try
        {
            await shopping.Add(book.Id);
            Feedback.Show($"Đã thêm “{book.Title}” vào giỏ hàng.");
        }
        catch (Exception ex) { Feedback.Show(ShoppingService.Error(ex)); }
    }
}
