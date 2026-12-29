using System.ComponentModel.DataAnnotations;

namespace SetupZone.Models;

public class CartItem
{
    public int CartId { get; set; }
    public Cart Cart { get; set; } = null!;
    public int ProductId { get; set; }

    [Range(1, int.MaxValue), ConcurrencyCheck]
    public int Quantity { get; set; }
}
