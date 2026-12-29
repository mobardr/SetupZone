using SetupZone.Models;

namespace SetupZone.ViewModels;

public class HomeViewModel
{
    public int ProductCount { get; init; }
    public List<Category> Categories { get; init; } = [];
    public ProductCard? FeaturedProduct { get; init; }
}
