namespace Libero.Shared.DTOs;

public class AddCartItemRequestDto
{
    public int BookId { get; set; }
    [System.ComponentModel.DataAnnotations.Range(1, int.MaxValue)]
    public int Quantity { get; set; } = 1;
}
