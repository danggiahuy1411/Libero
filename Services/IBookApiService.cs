using Libero.Shared.DTOs;

namespace Libero.Services;

public interface IBookApiService
{
    Task<List<BookDto>> GetAllBooksAsync();
    Task<CatalogPage> Search(string query, CancellationToken ct);
}