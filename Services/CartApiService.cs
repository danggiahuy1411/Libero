using System.Net.Http;
using System.Net.Http.Json;
using Libero.Shared.DTOs;

namespace Libero.Services;

public class CartApiService : ICartApiService
{
    private readonly HttpClient _httpClient;

    public CartApiService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<CartItemDto>> GetCartItemsAsync(int userId)
    {
        var result = await _httpClient.GetFromJsonAsync<List<CartItemDto>>($"api/carts/{userId}");
        return result ?? throw new InvalidOperationException("Dữ liệu giỏ hàng trả về rỗng.");
    }

    public async Task AddItemAsync(int userId, int bookId, int quantity)
    {
        using var response = await _httpClient.PostAsJsonAsync(
            $"api/carts/{userId}/items",
            new AddCartItemRequestDto { BookId = bookId, Quantity = quantity });
        response.EnsureSuccessStatusCode();
    }

    public async Task UpdateItemAsync(int userId, int bookId, int quantity)
    {
        using var response = await _httpClient.PutAsJsonAsync(
            $"api/carts/{userId}/items/{bookId}",
            new UpdateCartItemRequestDto { Quantity = quantity });
        response.EnsureSuccessStatusCode();
    }

    public async Task RemoveItemAsync(int userId, int bookId)
    {
        using var response = await _httpClient.DeleteAsync($"api/carts/{userId}/items/{bookId}");
        response.EnsureSuccessStatusCode();
    }

    public async Task ClearCartAsync(int userId)
    {
        using var response = await _httpClient.DeleteAsync($"api/carts/{userId}/items");
        response.EnsureSuccessStatusCode();
    }
}
