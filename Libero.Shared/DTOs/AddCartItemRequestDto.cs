namespace Libero.Shared.DTOs;

public class AddCartItemRequestDto
{
    public int BookId { get; set; }
    public int Quantity { get; set; } = 1;
}
