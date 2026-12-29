using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SetupZone.Data;
using SetupZone.Services;
using SetupZone.ViewModels;

namespace SetupZone.Controllers;

public class HomeController(ShopDbContext db, PricingService pricing) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var model = new HomeViewModel
        {
            ProductCount = await db.Products.CountAsync(),
            // Each category tile needs just one visible product for its cover.
            Categories = await db.Categories.AsNoTracking()
                .Where(c => c.Products.Any())
                .Include(c => c.Products.OrderBy(p => p.Id).Take(1))
                .OrderBy(c => c.Name)
                .ToListAsync(),
            FeaturedProduct = await ProductCard.WithRatings(
                pricing.WithPrices(db.Products.AsNoTracking().Include(p => p.Category)
                    .Where(p => p.Sku == ProductSeeder.FeaturedSku)), db.PublishedReviews).SingleOrDefaultAsync()
        };

        return View(model);
    }
}
