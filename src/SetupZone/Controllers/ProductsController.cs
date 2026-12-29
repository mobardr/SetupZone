using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SetupZone.Data;
using SetupZone.Models;
using SetupZone.Services;
using SetupZone.ViewModels;
using System.Security.Claims;

namespace SetupZone.Controllers;

public class ProductsController(ShopDbContext db, PricingService pricing) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] ProductListViewModel model)
    {
        model.Categories = await db.Categories.AsNoTracking()
            .Where(c => c.Products.Any())
            .OrderBy(c => c.Name)
            .ToListAsync();

        if (model.CategoryId.HasValue && !model.Categories.Any(c => c.Id == model.CategoryId))
        {
            ModelState.AddModelError(nameof(model.CategoryId), "Choose an available category.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var query = db.Products.AsNoTracking().Include(p => p.Category);
        var filtered = pricing.WithPrices(FilterProducts(query, model));
        if (model.DiscountedOnly)
            filtered = filtered.Where(p => p.ActivePercent != null);
        if (model.MinPrice.HasValue)
            filtered = filtered.Where(p => p.EffectivePrice >= model.MinPrice);
        if (model.MaxPrice.HasValue)
            filtered = filtered.Where(p => p.EffectivePrice <= model.MaxPrice);

        model.Products = await ProductCard.WithRatings(SortProducts(filtered, model.Sort), db.PublishedReviews)
            .ToListAsync();
        return View(model);
    }

    private static IQueryable<Product> FilterProducts(IQueryable<Product> query, ProductListViewModel filters)
    {
        // Each word can match a different field, for example "wireless keyboard".
        if (!string.IsNullOrWhiteSpace(filters.Search))
        {
            foreach (var word in filters.Search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                query = query.Where(p => p.Name.Contains(word) || p.Sku.Contains(word)
                    || p.Category.Name.Contains(word) || p.Description.Contains(word)
                    || p.Specifications.Contains(word));
            }
        }

        if (filters.CategoryId.HasValue)
            query = query.Where(p => p.CategoryId == filters.CategoryId);

        if (filters.Availability == "in-stock")
            query = query.Where(p => p.StockQuantity > 0);
        if (filters.Availability == "out-of-stock")
            query = query.Where(p => p.StockQuantity == 0);

        return query;
    }

    private IQueryable<PricedProduct> SortProducts(IQueryable<PricedProduct> query, string? sort)
    {
        return sort switch
        {
            "popular" => query.OrderByDescending(p => db.SoldItems
                .Where(i => i.ProductId == p.Product.Id)
                .Sum(i => (long)i.Quantity)).ThenBy(p => p.Product.Id),
            "price-asc" => query.OrderBy(p => p.EffectivePrice).ThenBy(p => p.Product.Id),
            "price-desc" => query.OrderByDescending(p => p.EffectivePrice).ThenBy(p => p.Product.Id),
            // Show one product from each category before its next variant.
            _ => query.OrderBy(p => p.Product.Category.Products.Count(other => other.Id < p.Product.Id))
                      .ThenBy(p => p.Product.Id)
        };
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var product = await pricing.WithPrices(db.Products.AsNoTracking().Include(p => p.Category))
            .SingleOrDefaultAsync(p => p.Product.Id == id);

        if (product is null)
        {
            return NotFound("Product not found.");
        }

        var owner = User.IsInRole(ShopRoles.Customer) ? User.FindFirstValue(ClaimTypes.NameIdentifier) : null;
        var reviews = await db.ProductReviews.AsNoTracking()
            .Where(r => r.ProductId == id && (!r.IsHidden || r.CustomerId == owner))
            .OrderByDescending(r => r.UpdatedAt).ThenByDescending(r => r.Id)
            .Select(r => new ReviewRow(r.Id, r.Rating, r.Comment, r.UpdatedAt, r.IsHidden, r.CustomerId == owner))
            .ToListAsync();
        return View(new ProductDetails(product, reviews, owner != null && await db.HasReceivedAsync(owner, id)));
    }
}
