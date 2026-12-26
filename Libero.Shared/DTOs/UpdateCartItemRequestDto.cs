namespace Libero.Shared.DTOs;

public class UpdateCartItemRequestDto
{
    [System.ComponentModel.DataAnnotations.Range(1, int.MaxValue)]
    public int Quantity { get; set; }
}
