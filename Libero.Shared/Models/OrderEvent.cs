using System.ComponentModel.DataAnnotations;

namespace Libero.Shared.Models;

public sealed class OrderEvent
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int ActorId { get; set; }
    public User Actor { get; set; } = null!;
    [MaxLength(50)] public required string Status { get; set; }
    [MaxLength(200)] public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
