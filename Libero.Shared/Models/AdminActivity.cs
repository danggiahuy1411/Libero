using System.ComponentModel.DataAnnotations;

namespace Libero.Shared.Models;

public sealed class AdminActivity
{
    public int Id { get; set; }
    public int ActorId { get; set; }
    public User Actor { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [MaxLength(400)] public required string Action { get; set; }
}
