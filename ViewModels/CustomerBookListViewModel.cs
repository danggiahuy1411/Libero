using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace Libero.ViewModels;

public partial class CustomerBookListViewModel : BaseViewModel
{
    private readonly IBookApiService _bookService;
    private readonly CustomerCartViewModel _cartViewModel;
    private List<BookDto> _allBooks = [];

    public ObservableCollection<string> SearchCategories { get; } = new() {
        "Tất cả",
        "Tên sách",
        "Tác giả",
        "Nhà xuất bản"
    };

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

    public CustomerBookListViewModel(IBookApiService bookService, CustomerCartViewModel cartViewModel)
    {
        _bookService = bookService;
        _cartViewModel = cartViewModel;
        SelectedCategory = SearchCategories[0];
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
            _allBooks = await _bookService.GetAllBooksAsync();
            Books = new ObservableCollection<BookDto>(_allBooks);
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
            Books = new ObservableCollection<BookDto>(_allBooks);
            return;
        }

        var kw = SearchKeyword.Trim();
        var filtered = SelectedCategory switch
        {
            "Tên sách" => _allBooks.Where(b => b.Title.Contains(kw, StringComparison.OrdinalIgnoreCase)),
            "Tác giả" => _allBooks.Where(b => b.Author.Contains(kw, StringComparison.OrdinalIgnoreCase)),
            "Nhà xuất bản" => _allBooks.Where(b => b.Publisher.Contains(kw, StringComparison.OrdinalIgnoreCase)),
            _ => _allBooks.Where(b =>
                b.Title.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                b.Author.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                b.Publisher.Contains(kw, StringComparison.OrdinalIgnoreCase))
        };

        Books = new ObservableCollection<BookDto>(filtered);
    }

    [RelayCommand]
    private async Task AddToCart(BookDto? book)
    {
        if (book is null)
        {
            return;
        }

        try
        {
            await _cartViewModel.AddBookAsync(book);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Không thể lưu sách vào giỏ hàng. Chi tiết: {ex.Message}";
        }
    }
}
