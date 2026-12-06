using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.ViewModels;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Threading;
using System.Collections.ObjectModel;

namespace Libero.ViewModels;

public partial class CustomerHomepageViewModel : BaseViewModel
{
    public ObservableCollection<string> SearchCategories { get; } = new()
    {
        "Tất cả",
        "Tên sách",
        "Tác giả",
        "ISBN",
        "Thể loại"
    };

    public ObservableCollection<string> PopularKeywords { get; } = new()
    {
        "Giải tích 1",
        "Lập trình C#",
        "Kinh tế vi mô",
        "IELTS"
    };

    [ObservableProperty]
    private string _selectedCategory;

    [ObservableProperty]
    private string _searchKeyword = string.Empty;

    public CustomerHomepageViewModel()
    {
        // Mặc định chọn "Tất cả"
        SelectedCategory = SearchCategories[0];
    }

    [RelayCommand]
    private void Search()
    {
        // Xử lý logic tìm kiếm với SelectedCategory và SearchKeyword
    }

    [RelayCommand]
    private void SelectPopularKeyword(string keyword)
    {
        SearchKeyword = keyword;
        Search();
    }
}
