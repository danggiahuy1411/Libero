using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Windows;

namespace Libero.ViewModels;

public partial class WarehouseViewModel : StaffPage
{
    private List<WarehouseBook> books = [];
    [ObservableProperty] private List<CategoryChoice> categories = [];
    [ObservableProperty] private WarehouseBook? selected;
    [ObservableProperty] private BookEdit draft = new();
    [ObservableProperty] private string price = "";
    [ObservableProperty] private string query = "";
    [ObservableProperty] private string filter = "Tất cả";
    [ObservableProperty] private string quantity = "";
    [ObservableProperty] private string reason = "";
    [ObservableProperty] private string operation = "Nhập kho";
    public string[] Operations { get; } = ["Nhập kho", "Xuất kho", "Kiểm kê thực tế"];
    public string[] Filters { get; } = ["Tất cả", "Đang bán", "Sắp hết", "Hết hàng", "Ngừng bán"];
    public bool Existing => Selected != null;
    public string Heading => Selected == null ? "Thêm sách mới" : $"Sách #{Selected.Id}   ·   Tồn {Selected.StockQuantity} cuốn";
    public IEnumerable<WarehouseBook> Rows => books.Where(b =>
        Matches(Query, b.Title, b.Author, b.Publisher, b.Category, b.Id.ToString()) && Filter switch
        {
            "Đang bán" => b.IsActive, "Sắp hết" => b.IsActive && b.StockQuantity is > 0 and <= 5,
            "Hết hàng" => b.IsActive && b.StockQuantity == 0, "Ngừng bán" => !b.IsActive, _ => true
        });

    public WarehouseViewModel(StaffService service) : base(service) => _ = Refresh();
    partial void OnQueryChanged(string value) => OnPropertyChanged(nameof(Rows));
    partial void OnFilterChanged(string value) => OnPropertyChanged(nameof(Rows));
    partial void OnSelectedChanged(WarehouseBook? value) => Populate(value);

    private void Populate(WarehouseBook? book)
    {
        Draft = book == null ? new BookEdit { CategoryId = Categories.FirstOrDefault()?.Id ?? 0 } :
            new BookEdit
            {
                Title = book.Title, Author = book.Author, Publisher = book.Publisher, CategoryId = book.CategoryId,
                Description = book.Description, IsActive = book.IsActive, ImageUrl = book.ImageUrl,
                Price = book.Price, Revision = book.Revision
            };
        Price = book?.Price.ToString("0.##", CultureInfo.CurrentCulture) ?? "";
        Reason = Quantity = "";
        Operation = Operations[0];
        OnPropertyChanged(nameof(Existing));
        OnPropertyChanged(nameof(Heading));
    }

    protected override async Task Load()
    {
        var id = Selected?.Id;
        Categories = await Api.Categories();
        await Reload(id);
    }

    private async Task Reload(int? id)
    {
        books = await Api.Books();
        OnPropertyChanged(nameof(Rows));
        Selected = Rows.FirstOrDefault(b => b.Id == id) ?? Rows.FirstOrDefault();
        Populate(Selected);
    }

    [RelayCommand]
    private void NewBook()
    {
        Selected = null;
        Populate(null);
        Message = "Sách mới có tồn kho bằng 0. Sau khi lưu, chọn Nhập kho để thêm số lượng.";
    }

    [RelayCommand]
    private Task Save() => Run(async () =>
    {
        if (!decimal.TryParse(Price.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out var price)
            || price != decimal.Round(price, 2))
        {
            Message = "Nhập đơn giá bằng số, không dùng dấu phân cách hàng nghìn.";
            return;
        }
        Draft.Price = price;
        if (!Validator.TryValidateObject(Draft, new ValidationContext(Draft), new List<ValidationResult>(), true))
        {
            Message = "Cần tên sách, tác giả, danh mục và đơn giá lớn hơn 0.";
            return;
        }
        if (!string.IsNullOrWhiteSpace(Draft.ImageUrl) &&
            (!Uri.TryCreate(Draft.ImageUrl.Trim(), UriKind.Absolute, out var image) || image.Scheme != "https"))
        {
            Message = "Dùng liên kết HTTPS cho ảnh bìa hoặc để trống.";
            return;
        }
        if (Selected?.IsActive == true && !Draft.IsActive &&
            MessageBox.Show($"Ngừng bán “{Selected.Title}”?", "Kho sách", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
            return;
        var id = await Api.Save(Selected?.Id, Draft);
        Query = "";
        Filter = Filters[0];
        await Reload(id);
        Message = $"Đã lưu sách #{id}.";
    });

    [RelayCommand]
    private Task Adjust() => Run(async () =>
    {
        if (Selected is not { } book) return;
        if (!int.TryParse(Quantity, out var number) || number < 0 || string.IsNullOrWhiteSpace(Reason))
        {
            Message = "Nhập số lượng nguyên không âm và lý do.";
            return;
        }
        var delta = Operation switch
        {
            "Xuất kho" => -number, "Kiểm kê thực tế" => number - book.StockQuantity, _ => number
        };
        var next = (long)book.StockQuantity + delta;
        if (delta == 0 || next is < 0 or > int.MaxValue)
        {
            Message = "Số lượng phải thay đổi và tồn kho không được âm.";
            return;
        }
        if (MessageBox.Show($"{book.Title}\nTồn kho: {book.StockQuantity} → {next} cuốn\n{Reason}",
            Operation, MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        await Api.Adjust(book.Id, new StockChange(delta, $"{Operation} · {Reason.Trim()}", book.Revision));
        await Reload(book.Id);
        Message = $"Đã cập nhật sách #{book.Id}. Tồn kho còn {next} cuốn.";
    });
}
