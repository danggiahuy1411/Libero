using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using Libero.Shared.DTOs;

namespace Libero.Services;

public sealed class StaffService(HttpClient http)
{
    public Task<Overview> Overview() => Read<Overview>("overview");
    public Task<List<WarehouseBook>> Books() => Read<List<WarehouseBook>>("books");
    public Task<List<CategoryChoice>> Categories() => Read<List<CategoryChoice>>("categories");
    public Task<List<Movement>> Movements() => Read<List<Movement>>("movements");
    public Task<List<StaffOrder>> Orders() => Read<List<StaffOrder>>("orders");

    private async Task<T> Read<T>(string path) =>
        await http.GetFromJsonAsync<T>("api/staff/" + path) ?? throw new HttpRequestException();

    public async Task<int> Save(int? id, BookEdit book)
    {
        using var response = id == null ? await http.PostAsJsonAsync("api/staff/books", book)
            : await http.PutAsJsonAsync($"api/staff/books/{id}", book);
        await Check(response);
        return await response.Content.ReadFromJsonAsync<int>();
    }

    public async Task Adjust(int id, StockChange change)
    {
        using var response = await http.PostAsJsonAsync($"api/staff/books/{id}/stock", change);
        await Check(response);
    }

    public async Task Process(int id, Transition transition)
    {
        using var response = await http.PostAsJsonAsync($"api/staff/orders/{id}/status", transition);
        await Check(response);
    }

    private static async Task Check(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.Conflict)
            throw new HttpRequestException(await response.Content.ReadAsStringAsync(), null, response.StatusCode);
        response.EnsureSuccessStatusCode();
    }
}
