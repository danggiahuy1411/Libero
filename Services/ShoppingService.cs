using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using Libero.Shared.DTOs;

namespace Libero.Services;

public sealed partial class ShoppingService(HttpClient http)
{
    public static event Action? CartChanged;
    public static event Action<int>? CartCountChanged;
    public Task<Bill> Invoice(int id) => Read<Bill>($"api/commerce/orders/{id}/bill");
    public Task<List<Supplier>> Suppliers() => Read<List<Supplier>>("api/operations/suppliers");
    public Task SaveSupplier(Supplier value) => Send(HttpMethod.Put,"api/operations/suppliers",value);
    public Task Receive(Receive value) => Send(HttpMethod.Post,"api/operations/receipts",value);
    public Task<List<StockChoice>> Stock(string query) => Read<List<StockChoice>>($"api/operations/stock?q={Uri.EscapeDataString(query)}");
    public Task<Margin> Profit(DateTime from,DateTime to) => Read<Margin>($"api/operations/margin?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}");
    public Task<List<ReceiptRow>> Receipts(long? before) => Read<List<ReceiptRow>>($"api/operations/receipts?before={before}");
    public Task<List<AuditRow>> Audit(long? before) => Read<List<AuditRow>>($"api/operations/audit?before={before}");

    public Task<BookDto> Book(int id) => Read<BookDto>($"api/books/{id}");
    public async Task<List<CartLine>> Cart()
    {
        var lines = await Read<List<CartLine>>("api/cart");
        CartCountChanged?.Invoke(lines.Sum(i => i.Quantity));
        return lines;
    }
    public Task<List<Purchase>> Orders() => Read<List<Purchase>>("api/orders");

    public async Task Add(int id)
    {
        await Send(HttpMethod.Post, $"api/cart/{id}", new QuantityRequest(1));
        CartChanged?.Invoke();
    }
    public async Task Set(int id, int quantity)
    {
        if (quantity == 0) { await Remove(id); return; }
        await Send(HttpMethod.Put, $"api/cart/{id}", new QuantityRequest(quantity));
        CartChanged?.Invoke();
    }
    public async Task Remove(int id)
    {
        await Send(HttpMethod.Delete, $"api/cart/{id}");
        CartChanged?.Invoke();
    }
    public async Task Clear()
    {
        await Send(HttpMethod.Delete, "api/cart");
        CartCountChanged?.Invoke(0);
    }
    public Task Cancel(int id) => Send(HttpMethod.Post, $"api/orders/{id}/cancel");

    public async Task<int> Checkout(CheckoutRequest request)
    {
        using var response = await http.PostAsJsonAsync("api/orders", request);
        await Check(response);
        var id = await response.Content.ReadFromJsonAsync<int>();
        CartCountChanged?.Invoke(0);
        return id;
    }

    public async Task Reorder(int id)
    {
        await Send(HttpMethod.Post, $"api/orders/{id}/reorder");
        CartChanged?.Invoke();
    }

    public Task Favorite(int id, bool save) => Send(save ? HttpMethod.Put : HttpMethod.Delete, $"api/customer/favorites/{id}");
    public Task<BookExtras> Extras(int id) => Read<BookExtras>($"api/customer/books/{id}");
    public Task Review(int id, ReviewInput input) => Send(HttpMethod.Post, $"api/customer/books/{id}/reviews", input);
    public Task<List<SavedAddress>> Addresses() => Read<List<SavedAddress>>("api/customer/addresses");
    public async Task<int> SaveAddress(int? id, AddressInput input)
    {
        using var response = id.HasValue
            ? await http.PutAsJsonAsync($"api/customer/addresses/{id}", input)
            : await http.PostAsJsonAsync("api/customer/addresses", input);
        await Check(response);
        return await response.Content.ReadFromJsonAsync<int>();
    }
    public Task DeleteAddress(int id) => Send(HttpMethod.Delete, $"api/customer/addresses/{id}");

    public Task<Pricing> Quote(string? code = null, bool express = false) =>
        Read<Pricing>($"api/orders/quote?coupon={Uri.EscapeDataString(code ?? "")}&express={express}");

    public record PaymentLink(string Url);
    public async Task Pay(int id)
    {
        var link = await Read<PaymentLink>($"api/vnpay/{id}");
        var uri = new Uri(link.Url);
        if (uri.Scheme != "https" || uri.Host is not ("sandbox.vnpayment.vn" or "pay.vnpay.vn"))
            throw new InvalidOperationException();
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }

    public Task<List<ServiceCase>> Cases() => Read<List<ServiceCase>>("api/commerce/orders");
    public Task<List<Promotion>> Offers() => Read<List<Promotion>>("api/commerce/offers");
    public Task<List<Moderation>> Reviews() => Read<List<Moderation>>("api/commerce/reviews");
    public Task Save(Promotion offer) => Send(HttpMethod.Put,"api/commerce/offers",offer);
    public Task Moderate(Moderation review) => Send(HttpMethod.Put,$"api/commerce/reviews/{review.Id}/{!review.Hidden}");
    public Task Process(int id, CaseAction action) => Send(HttpMethod.Post,$"api/commerce/orders/{id}",action);

    private async Task<T> Read<T>(string path)
    {
        using var response = await http.GetAsync(path);
        await Check(response);
        return await response.Content.ReadFromJsonAsync<T>() ?? throw new HttpRequestException();
    }

    private async Task Send(HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body != null) request.Content = JsonContent.Create(body);
        using var response = await http.SendAsync(request);
        await Check(response);
    }

    private static async Task Check(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.Conflict)
            throw new HttpRequestException(await response.Content.ReadAsStringAsync(), null, response.StatusCode);
        response.EnsureSuccessStatusCode();
    }

    public static string Error(Exception error) => error switch
    {
        HttpRequestException { StatusCode: HttpStatusCode.Conflict } => error.Message,
        HttpRequestException { StatusCode: HttpStatusCode.Forbidden } => "Bạn chưa được cấp quyền sử dụng chức năng này.",
        HttpRequestException { StatusCode: HttpStatusCode.BadRequest } => "Vui lòng kiểm tra lại thông tin đã nhập.",
        HttpRequestException { StatusCode: HttpStatusCode.NotFound } => "Sách hoặc đơn hàng không còn khả dụng.",
        HttpRequestException { StatusCode: HttpStatusCode.Unauthorized } => "Phiên đã hết hạn. Vui lòng đăng nhập lại.",
        _ => "Không thể xác nhận kết quả. Hãy kiểm tra kết nối, giỏ hàng và đơn mua trước khi thử lại."
    };
}
