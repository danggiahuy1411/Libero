using Libero.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Libero.API.Data;

public class AccountRecord
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
}

public sealed class DeliveryAddress : AccountRecord
{
    public required string Receiver { get; set; }
    public required string Phone { get; set; }
    public required string Address { get; set; }
    public bool IsDefault { get; set; }
}

[Index(nameof(UserId), nameof(BookId), IsUnique = true)]
public sealed class Favorite : AccountRecord
{
    public int BookId { get; set; }
    public Book Book { get; set; } = null!;
}

[Index(nameof(UserId), nameof(BookId), IsUnique = true)]
public sealed class BookReview : AccountRecord
{
    public bool Hidden { get; set; }
    public int BookId { get; set; }
    public Book Book { get; set; } = null!;
    public int Stars { get; set; }
    public required string Comment { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class OrderEmail
{
    public int Id { get; set; }
    public required Order Order { get; set; }
    public int OrderId { get; set; }
    public required string Recipient { get; set; }
    public DateTime NextAttempt { get; set; } = DateTime.UtcNow;
    public int Attempts { get; set; }
}
