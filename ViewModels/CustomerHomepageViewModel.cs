using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;
using Libero.Shared.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace Libero.ViewModels;

public partial class CustomerHomepageViewModel : CatalogViewModel
{
    private readonly IBookApiService _bookService;
    private List<BookDto> _allBooks = [];

    public ObservableCollection<string> SearchCategories { get; } = new()
    {
        "Tất cả",
        "Tên sách",
        "Tác giả",
        "Nhà xuất bản",
        "Danh mục",
        "Thể loại"
    };

    public ObservableCollection<string> PopularKeywords { get; } = [];

    [ObservableProperty]
    private string _selectedCategory;

    [ObservableProperty]
    private string _searchKeyword = string.Empty;

    [ObservableProperty]
    private ObservableCollection<BookDto> _books = [];

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    public CustomerHomepageViewModel(IBookApiService bookService, ShoppingService shopping) : base(shopping)
    {
        _bookService = bookService;
        SelectedCategory = SearchCategories[0];

        // Tự động load toàn bộ sách ngay khi khởi tạo ViewModel
        _ = LoadBooksAsync();
    }

    [RelayCommand]
    public async Task LoadBooksAsync()
    {
        if (IsLoading) return;
        IsLoading = true;
        ErrorMessage = string.Empty;
        try
        {
            _allBooks = (await _bookService.GetAllBooksAsync())
                .OrderByDescending(book => book.CreatedAt)
                .ToList();
            PopularKeywords.Clear();
            foreach (var author in _allBooks.Select(b => b.Author).Distinct().Take(3)) PopularKeywords.Add(author);
            Search();
        }
        catch (Exception ex)
        {
            Books = [];
            ErrorMessage = $"Không thể tải danh sách sách. Hãy kiểm tra API (http://localhost:5000). Chi tiết: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    partial void OnSearchKeywordChanged(string value) => Search();
    partial void OnSelectedCategoryChanged(string value) => Search();

    [RelayCommand]
    private void Search()
    {
        if (string.IsNullOrWhiteSpace(SearchKeyword))
        {
            // Xóa từ khóa -> trả lại toàn bộ danh sách sách
            Books = new ObservableCollection<BookDto>(_allBooks.Take(10));
            return;
        }

        var kw = SearchKeyword.Trim();
        var filtered = SelectedCategory switch
        {
            "Tên sách" => _allBooks.Where(b => b.Title.Contains(kw, StringComparison.OrdinalIgnoreCase)),
            "Tác giả" => _allBooks.Where(b => b.Author.Contains(kw, StringComparison.OrdinalIgnoreCase)),
            "Nhà xuất bản" => _allBooks.Where(b => b.Publisher.Contains(kw, StringComparison.OrdinalIgnoreCase)),
            "Danh mục" => _allBooks.Where(b => b.Category.Contains(kw, StringComparison.OrdinalIgnoreCase)),
            "Thể loại" => _allBooks.Where(b => b.GenreText.Contains(kw, StringComparison.OrdinalIgnoreCase)),
            _ => _allBooks.Where(b =>
                b.Category.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                b.GenreText.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                b.Title.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                b.Author.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                b.Publisher.Contains(kw, StringComparison.OrdinalIgnoreCase))
        };

        Books = new ObservableCollection<BookDto>(filtered);
    }

    [RelayCommand]
    private void SelectPopularKeyword(string keyword)
    {
        SelectedCategory = SearchCategories[0];
        SearchKeyword = keyword;
    }
}
