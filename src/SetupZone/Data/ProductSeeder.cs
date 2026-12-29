using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SetupZone.Models;

namespace SetupZone.Data;

public static class ProductSeeder
{
    public const string FeaturedSku = "OR27";

    public static async Task SeedAsync(ShopDbContext db)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data", "products.json");
        await using var file = File.OpenRead(path);
        using var catalog = await JsonDocument.ParseAsync(file);

        // Hidden and soft-deleted products still own their SKUs.
        var knownSkus = await db.Products.IgnoreQueryFilters()
            .Select(p => p.Sku)
            .ToHashSetAsync(StringComparer.OrdinalIgnoreCase);
        var categories = await db.Categories
            .ToDictionaryAsync(c => c.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var row in catalog.RootElement.EnumerateArray())
        {
            var sku = row.GetProperty("sku").GetString()?.Trim() ?? string.Empty;
            // Add returns false for existing products and repeated rows in the file.
            if (!knownSkus.Add(sku))
            {
                continue;
            }

            var categoryName = row.GetProperty("category").GetString()?.Trim() ?? string.Empty;
            if (!categories.TryGetValue(categoryName, out var category))
            {
                category = new Category { Name = categoryName };
                Validator.ValidateObject(category, new ValidationContext(category), validateAllProperties: true);
                categories.Add(categoryName, category);
            }

            var product = new Product
            {
                Sku = sku,
                Name = row.GetProperty("name").GetString() ?? string.Empty,
                Description = row.GetProperty("description").GetString() ?? string.Empty,
                Specifications = row.GetProperty("specifications").GetString() ?? string.Empty,
                Price = row.GetProperty("price").GetDecimal(),
                StockQuantity = row.GetProperty("stockQuantity").GetInt32(),
                ImagePath = row.GetProperty("imagePath").GetString() ?? string.Empty,
                ImageTile = row.GetProperty("imageTile").Deserialize<int?>(),
                Category = category
            };

            Validator.ValidateObject(product, new ValidationContext(product), validateAllProperties: true);
            db.Products.Add(product);
        }

        await db.SaveChangesAsync();
    }
}
