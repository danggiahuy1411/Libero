using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using Libero.Shared.DTOs;

namespace Libero.Services;

public sealed class AdminService(HttpClient http)
{
    public Task<List<AdminUser>> Users() => Read<List<AdminUser>>("api/users");
    public Task<CatalogSetup> Catalog() => Read<CatalogSetup>("api/admin/catalog");
    public Task<SalesReport> Report(DateOnly from, DateOnly to) =>
        Read<SalesReport>(FormattableString.Invariant($"api/admin/reports?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"));

    public async Task<int> Create(CreateStaff employee)
    {
        using var response = await http.PostAsJsonAsync("api/users/staff", employee);
        await Check(response);
        return await response.Content.ReadFromJsonAsync<int>();
    }

    public Task Access(int id, ChangeAccess data) => Send(HttpMethod.Put, $"api/users/{id}/access", data);
    public Task Classify(int id, Classification data) => Send(HttpMethod.Put, $"api/admin/catalog/books/{id}/classification", data);

    public Task SaveTerm(string kind, Taxon? term, string name) =>
        Send(term == null ? HttpMethod.Post : HttpMethod.Put,
            $"api/admin/catalog/{kind}" + (term == null ? "" : $"/{term.Id}"), new TermEdit(name, term?.Name));

    public async Task DeleteTerm(string kind, Taxon term)
    {
        using var response = await http.DeleteAsync($"api/admin/catalog/{kind}/{term.Id}?name={Uri.EscapeDataString(term.Name)}");
        await Check(response);
    }

    private async Task<T> Read<T>(string path) =>
        await http.GetFromJsonAsync<T>(path) ?? throw new HttpRequestException();

    private async Task Send<T>(HttpMethod method, string path, T data)
    {
        using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(data) };
        using var response = await http.SendAsync(request);
        await Check(response);
    }

    private static async Task Check(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.Conflict)
            throw new HttpRequestException(await response.Content.ReadAsStringAsync(), null, response.StatusCode);
        response.EnsureSuccessStatusCode();
    }
}
