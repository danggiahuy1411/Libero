namespace Libero.Shared.DTOs;

public class CartItemDto
{
    public BookDto Book { get; set; } = new();
    public int Quantity { get; set; }
}
