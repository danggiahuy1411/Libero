using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;
using System.Net.Http;
using System.Text.Json;

namespace Libero.ViewModels;

public record OrderItemRow(OrderLine Line, BookDto Cover)
{
    public string Title => Line.Title;
    public string Author => Cover.Author;
    public bool HasAuthor => !string.IsNullOrWhiteSpace(Cover.Author);
    public int Quantity => Line.Quantity;
    public decimal UnitPrice => Line.UnitPrice;
    public decimal Subtotal => Line.Subtotal;
    public bool HasMultiple => Line.Quantity > 1;
}

public record OrderCard(Purchase Order, IReadOnlyList<OrderItemRow>? ItemRows = null)
{
    public IReadOnlyList<OrderItemRow> DisplayItems => ItemRows ?? Order.Items
        .Select(i => new OrderItemRow(i, new BookDto { Id = i.BookId, Title = i.Title }))
        .ToList();
    public bool CanCancel => Order.Status == "Pending" && !Order.PaidOnline;
    public string Heading => $"Đơn #{Order.Id}    ·    {Order.OrderDate.ToUniversalTime().AddHours(7):dd/MM/yyyy HH:mm}";
    public string State => StaffOrderRow.Label(Order.Status);
    public IEnumerable<string> Timeline => Order.History.Select(step =>
        $"{step.CreatedAt.ToUniversalTime().AddHours(7):dd/MM/yyyy HH:mm}   ·   {StaffOrderRow.Label(step.Status)}" +
        (string.IsNullOrWhiteSpace(step.Reason) ? "" : $" · {step.Reason}"));
}

public partial class CustomerOrdersViewModel : BaseViewModel
{
    private readonly ShoppingService _shop;
    private readonly IBookApiService? _books;
    private List<OrderCard> orders = [];
    [ObservableProperty] private string query = "";
    [ObservableProperty] private string filter = "Tất cả";
    public string[] Filters { get; } = StaffOrderRow.StatusFilters;
    public PageSlice<OrderCard> Pager { get; } = new(8);
    partial void OnQueryChanged(string value) => Apply();
    partial void OnFilterChanged(string value) => Apply();
    private void Apply()
    {
        var key = Query.Trim().TrimStart('#');
        Pager.Reset(orders.Where(o => (Filter == Filters[0] || Filter == o.State) &&
            (o.Order.Id.ToString().Contains(key) ||
             o.Order.Items.Any(i => i.Title.Contains(key, StringComparison.OrdinalIgnoreCase)))));
    }
    [ObservableProperty] private string message = "";
    public override bool Busy => !Ready;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Busy))] private bool ready = true;

    public CustomerOrdersViewModel(ShoppingService shop, IBookApiService? books = null)
    {
        _shop = shop;
        _books = books;
        _ = Refresh();
    }

    [RelayCommand] private Task Refresh() => Load(null);

    [RelayCommand]
    private async Task Cancel(OrderCard card)
    {
        if (card.CanCancel && Feedback.Confirm($"Hủy đơn #{card.Order.Id}?", "Xác nhận hủy đơn"))
            await Load(card.Order.Id);
    }

    [RelayCommand]
    private async Task Reorder(OrderCard card)
    {
        if (!Ready || !Feedback.Confirm($"Thêm sách của đơn #{card.Order.Id} vào giỏ theo giá hiện tại?", "Mua lại")) return;
        Ready = false;
        try
        {
            await _shop.Reorder(card.Order.Id);
            Message = "Đã thêm sách. Mở Giỏ hàng để kiểm tra giá và đặt đơn.";
            Feedback.Show(Message);
        }
        catch (Exception ex) { Message = ShoppingService.Error(ex); }
        finally { Ready = true; }
    }

    private async Task Load(int? cancelId)
    {
        if (!Ready) return;
        Ready = false;
        try
        {
            if (cancelId.HasValue) await _shop.Cancel(cancelId.Value);
            var rawOrders = await _shop.Orders();
            var covers = await LoadBookCoversAsync(rawOrders);
            orders = rawOrders.Select(o => new OrderCard(
                o,
                o.Items.Select(i => BuildItemRow(i, covers)).ToList()
            )).ToList();
            Apply();
            if (cancelId.HasValue) Feedback.Show($"Đã hủy đơn #{cancelId}.");
            Message = orders.Count == 0 ? "Bạn chưa có đơn mua." : "";
        }
        catch (Exception ex) { Message = ShoppingService.Error(ex); }
        finally { Ready = true; }
    }

    private async Task<Dictionary<int, BookDto>> LoadBookCoversAsync(IEnumerable<Purchase> purchases)
    {
        var lookup = new Dictionary<int, BookDto>();
        var neededIds = purchases
            .SelectMany(p => p.Items)
            .Select(i => i.BookId)
            .Distinct()
            .ToList();

        if (neededIds.Count == 0) return lookup;

        bool catalogLoaded = false;
        if (_books != null)
        {
            try
            {
                foreach (var book in await _books.GetAllBooksAsync())
                    lookup[book.Id] = book;
                catalogLoaded = true;
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
            {
                // Bỏ qua lỗi danh mục, dùng bìa dự phòng theo BookId + Title
            }
        }

        // Chỉ gọi bù khi danh mục tải thành công (phòng trường hợp kho > 240 sách hoặc sách ngừng bán)
        if (_books == null || catalogLoaded)
        {
            foreach (var id in neededIds.Where(id => !lookup.ContainsKey(id)))
            {
                try
                {
                    lookup[id] = await _shop.Book(id);
                }
                catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
                {
                    // Sách không còn khả dụng -> giữ bìa dự phòng
                }
            }
        }

        return lookup;
    }

    private static OrderItemRow BuildItemRow(OrderLine line, Dictionary<int, BookDto> covers)
    {
        var cover = covers.TryGetValue(line.BookId, out var found)
            ? new BookDto
            {
                Id = found.Id,
                Title = line.Title, // Giữ đúng tên sách lúc mua
                Author = found.Author,
                ImageUrl = found.ImageUrl
            }
            : new BookDto { Id = line.BookId, Title = line.Title };

        return new OrderItemRow(line, cover);
    }
}