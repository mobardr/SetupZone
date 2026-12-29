namespace SetupZone.Models;

public class ProductReview
{
    public int Id { get; set; }
    public required string CustomerId { get; set; }
    public int ProductId { get; set; }
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public bool IsHidden { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
