namespace SetupZone.Models;

public class Cart
{
    public int Id { get; set; }
    public required string CustomerId { get; set; }
    public List<CartItem> Items { get; set; } = [];
}
