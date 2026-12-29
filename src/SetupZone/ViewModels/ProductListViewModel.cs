using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SetupZone.Models;

namespace SetupZone.ViewModels;

public class ProductListViewModel : IValidatableObject
{
    [StringLength(100, ErrorMessage = "Search with up to 100 characters.")]
    public string? Search { get; set; }

    [Display(Name = "Category")]
    public int? CategoryId { get; set; }
    public bool DiscountedOnly { get; set; }

    [Display(Name = "Minimum price")]
    [Range(typeof(decimal), "0", "9999999999999999.99", ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Enter a valid minimum price of zero or more.")]
    public decimal? MinPrice { get; set; }

    [Display(Name = "Maximum price")]
    [Range(typeof(decimal), "0", "9999999999999999.99", ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Enter a valid maximum price of zero or more.")]
    public decimal? MaxPrice { get; set; }

    [RegularExpression("in-stock|out-of-stock", ErrorMessage = "Choose a valid stock option.")]
    public string? Availability { get; set; }

    [RegularExpression("price-asc|price-desc|popular", ErrorMessage = "Choose a valid sort order.")]
    public string? Sort { get; set; }

    // Only the controller supplies the data for the results and filter options.
    [BindNever]
    public List<ProductCard> Products { get; set; } = [];

    [BindNever]
    public List<Category> Categories { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (MinPrice > MaxPrice)
        {
            yield return new ValidationResult("Maximum price must be at least the minimum price.");
        }

        if ((MinPrice is decimal min && decimal.Round(min, 2) != min) ||
            (MaxPrice is decimal max && decimal.Round(max, 2) != max))
        {
            yield return new ValidationResult("Use no more than two decimal places for prices.");
        }
    }
}
