using System.ComponentModel.DataAnnotations;

namespace Libero.Shared.DTOs;

public record CategoryChoice(int Id, string Name);
public record WarehouseBook(int Id, string Title, string Author, string? Publisher, int CategoryId,
    string Category, decimal Price, string? ImageUrl, string? Description, int StockQuantity,
    bool IsActive, Guid Revision);

public sealed class BookEdit
{
    [Required, MaxLength(200)] public string Title { get; set; } = "";
    [Required, MaxLength(100)] public string Author { get; set; } = "";
    [MaxLength(100)] public string? Publisher { get; set; }
    [Range(1, int.MaxValue)] public int CategoryId { get; set; }
    [Range(typeof(decimal), "1", "9999999999")] public decimal Price { get; set; }
    [MaxLength(1000)] public string? ImageUrl { get; set; }
    [MaxLength(20000)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid Revision { get; set; }
}

public record StockChange(int Delta, [Required, MaxLength(255)] string Reason, Guid Revision);
public record Movement(int Id, DateTime CreatedAt, int BookId, string Title, int Change,
    int? Remaining, string? Staff, string? Reason, int? OrderId);
public record Transition([Required] string From, [Required] string To, [MaxLength(200)] string? Reason)
{
    public int? EventId { get; init; }
    public Dictionary<int, int>? Sellable { get; init; }
}
public record StatusEntry(DateTime CreatedAt, string Actor, string Status, string? Reason, int Id = 0);
public record StaffOrder(Purchase Order, string Customer, string? ProcessedBy, List<StatusEntry> History);
public record Overview(int Titles, long Units, int OutOfStock, int LowStock, int Pending, int Confirmed, int Shipping, int DeliveryFailed = 0, int Returning = 0);
