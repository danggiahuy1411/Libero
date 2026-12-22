using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;
using System.Windows;

namespace Libero.ViewModels;

public partial class GenreOption(Taxon genre, bool included) : ObservableObject
{
    public Taxon Genre => genre;
    [ObservableProperty] private bool chosen = included;
}

public partial class AdminCatalogViewModel : RemotePage
{
    private readonly AdminService api;
    [ObservableProperty] private CatalogSetup catalog = new([], [], []);
    [ObservableProperty] private string query = "";
    [ObservableProperty] private string filter = "Danh mục";
    [ObservableProperty] private Taxon? selected;
    [ObservableProperty] private string name = "";
    [ObservableProperty] private ClassifiedBook? book;
    [ObservableProperty] private int categoryId;
    [ObservableProperty] private List<GenreOption> options = [];

    public string[] Filters { get; } = ["Danh mục", "Thể loại"];
    private string Kind => Filter == Filters[0] ? "categories" : "genres";
    public IEnumerable<Taxon> Rows => Kind == "categories" ? Catalog.Categories : Catalog.Genres;
    public IEnumerable<ClassifiedBook> Books => Catalog.Books.Where(b => Matches(Query, b.Title, b.Id.ToString()));
    public string SaveLabel => Selected == null ? $"Thêm {Filter.ToLower()}" : "Lưu tên mới";

    public AdminCatalogViewModel(AdminService service)
    {
        api = service;
        _ = Refresh();
    }

    partial void OnQueryChanged(string value) => SelectBook(Book?.Id);
    partial void OnFilterChanged(string value)
    {
        OnPropertyChanged(nameof(Rows));
        NewTerm();
    }
    partial void OnSelectedChanged(Taxon? value)
    {
        Name = value?.Name ?? "";
        OnPropertyChanged(nameof(SaveLabel));
    }
    partial void OnBookChanged(ClassifiedBook? value)
    {
        CategoryId = value?.CategoryId ?? 0;
        Options = Catalog.Genres.Select(g => new GenreOption(g, value?.GenreIds.Contains(g.Id) == true)).ToList();
    }
    private void SelectBook(int? id)
    {
        OnPropertyChanged(nameof(Books));
        Book = Books.FirstOrDefault(b => b.Id == id) ?? Books.FirstOrDefault();
        OnBookChanged(Book);
    }

    protected override async Task Load()
    {
        var id = Book?.Id;
        Catalog = await api.Catalog();
        OnPropertyChanged(nameof(Rows));
        NewTerm();
        SelectBook(id);
    }

    [RelayCommand]
    private void NewTerm()
    {
        Selected = null;
        Name = "";
        OnPropertyChanged(nameof(SaveLabel));
    }

    [RelayCommand]
    private Task Save() => Run(async () =>
    {
        var name = Name.Trim();
        var max = Kind == "categories" ? 50 : 100;
        if (name.Length == 0 || name.Length > max) { Message = $"Tên cần từ 1 đến {max} ký tự."; return; }
        await api.SaveTerm(Kind, Selected, name);
        await Load();
        Selected = Rows.FirstOrDefault(t => t.Name == name);
        Message = $"Đã lưu {name}.";
    });

    [RelayCommand]
    private Task Delete() => Run(async () =>
    {
        if (Selected is not { } item) { Message = "Chọn mục cần xóa."; return; }
        if (item.BookCount != 0) { Message = "Hãy chuyển các sách sang mục khác trước khi xóa."; return; }
        if (MessageBox.Show($"Xóa “{item.Name}”?", "Xác nhận", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        await api.DeleteTerm(Kind, item);
        await Load();
        Message = $"Đã xóa {item.Name}.";
    });

    [RelayCommand]
    private Task Assign() => Run(async () =>
    {
        if (Book is not { } current || CategoryId < 1) { Message = "Chọn sách và danh mục."; return; }
        var ids = Options.Where(x => x.Chosen).Select(x => x.Genre.Id).ToArray();
        await api.Classify(current.Id, new Classification(CategoryId, ids, current.Revision));
        await Load();
        Message = $"Đã phân loại {current.Title}.";
    });
}
