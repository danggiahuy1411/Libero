using Libero.Shared.DTOs;

namespace Libero.Services;

public interface ICartApiService
{
    Task<List<CartItemDto>> GetCartItemsAsync(int userId);
    Task AddItemAsync(int userId, int bookId, int quantity);
    Task UpdateItemAsync(int userId, int bookId, int quantity);
    Task RemoveItemAsync(int userId, int bookId);
    Task ClearCartAsync(int userId);
}
