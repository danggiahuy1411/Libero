using System.Net.Http;
using System.Net.Http.Json;
using Libero.Shared.DTOs;

namespace Libero.Services;

public class BookApiService : IBookApiService
{
    private readonly HttpClient _httpClient;

    public BookApiService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<CatalogPage> Search(string query, CancellationToken ct) =>
        await _httpClient.GetFromJsonAsync<CatalogPage>("api/books/search?" + query,ct)
            ?? throw new HttpRequestException();

    public async Task<List<BookDto>> GetAllBooksAsync()
    {
        var result = await _httpClient.GetFromJsonAsync<List<BookDto>>("api/books?limit=240");
        return result ?? [];
    }
}