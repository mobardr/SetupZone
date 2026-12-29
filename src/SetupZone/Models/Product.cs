using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace SetupZone.Models;

public class Product
{
    public int Id { get; set; }

    [Required, StringLength(32)]
    public string Sku { get; set; } = string.Empty;

    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(1000)]
    public string Description { get; set; } = string.Empty;

    [Required, StringLength(2000)]
    public string Specifications { get; set; } = string.Empty;

    [Precision(18, 2)]
    [Range(typeof(decimal), "0.01", "9999999999999999.99", ParseLimitsInInvariantCulture = true)]
    public decimal Price { get; set; }

    [Precision(5, 2)]
    public decimal? DiscountPercent { get; set; }
    public DateTimeOffset? DiscountStart { get; set; }
    public DateTimeOffset? DiscountEnd { get; set; }

    [Range(0, int.MaxValue)]
    public int StockQuantity { get; set; }

    [Required, StringLength(200)]
    [RegularExpression(@"/images/[a-zA-Z0-9_-]+\.(png|jpg|jpeg|webp)",
        ErrorMessage = "Choose a local product image from /images/.")]
    public string ImagePath { get; set; } = string.Empty;

    [Range(0, 5)]
    public int? ImageTile { get; set; }

    public bool IsVisible { get; set; } = true;
    public bool IsDeleted { get; set; }

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
}
