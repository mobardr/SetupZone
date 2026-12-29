using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SetupZone.Models;

namespace SetupZone.ViewModels;

public class AdminProductForm : IValidatableObject
{
    [Display(Name = "SKU"), Required, StringLength(32)]
    public string Sku { get; set; } = string.Empty;

    [Display(Name = "Product name"), Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Category"), Required]
    public int? CategoryId { get; set; }

    [Display(Name = "Original price (₪)"), Required]
    [Range(typeof(decimal), "0.01", "9999999999999999.99", ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Enter a positive price that fits in 16 digits before the decimal point.")]
    public decimal? Price { get; set; }

    [Display(Name = "Stock quantity"), Required]
    [Range(0, int.MaxValue, ErrorMessage = "Stock must be a whole number of zero or more.")]
    public int? StockQuantity { get; set; }

    public int? OriginalStockQuantity { get; set; }

    [Required, StringLength(1000)]
    public string Description { get; set; } = string.Empty;

    [Required, StringLength(2000)]
    public string Specifications { get; set; } = string.Empty;

    [Display(Name = "Visible in the store")]
    public bool IsVisible { get; set; } = true;

    public string? ImageChoice { get; set; }

    [Display(Name = "Upload an image")]
    public IFormFile? Upload { get; set; }

    [BindNever]
    public int? Id { get; set; }

    [BindNever]
    public string? CurrentImagePath { get; set; }

    [BindNever]
    public int? CurrentImageTile { get; set; }

    [BindNever]
    public List<Category> Categories { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Price is decimal price && decimal.Round(price, 2) != price)
            yield return new ValidationResult("Use at most two decimal places for the price.", [nameof(Price)]);
    }
}

// Only these server-defined keys can select a square in an image sheet.
public record AdminProductImage(string Sheet, int Tile, string Label)
{
    public string Key => $"{Sheet}-{Tile}";
    public string Path => $"/images/gear-{Sheet}.png";

    public static IReadOnlyList<AdminProductImage> Gallery { get; } =
    [
        new("dark", 0, "Dark keyboard"), new("dark", 1, "Dark headset"),
        new("dark", 2, "Dark mouse"), new("dark", 3, "Flat monitor"),
        new("dark", 4, "Gaming chair"), new("dark", 5, "Microphone"),
        new("light", 0, "Light keyboard"), new("light", 1, "Light headset"),
        new("light", 2, "Light mouse"), new("light", 3, "Curved monitor"),
        new("light", 4, "Mesh chair"), new("light", 5, "Speakers")
    ];
}
