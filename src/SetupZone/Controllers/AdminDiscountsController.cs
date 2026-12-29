using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SetupZone.Data;
using SetupZone.Models;
using SetupZone.Services;
using SetupZone.ViewModels;

namespace SetupZone.Controllers;

[Authorize(Roles = ShopRoles.Administrator)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdminDiscountsController(ShopDbContext db, PricingService pricing) : Controller
{
    private IQueryable<Product> Products => db.Products.IgnoreQueryFilters().Where(p => !p.IsDeleted);

    [HttpGet]
    public async Task<IActionResult> Index(string? search, bool activeOnly = false)
    {
        var query = Products.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(p => p.Name.Contains(term) || p.Sku.Contains(term));
        }
        var priced = pricing.WithPrices(query);
        if (activeOnly) priced = priced.Where(p => p.ActivePercent != null);

        return View(await priced.OrderByDescending(p => p.ActivePercent.HasValue)
            .ThenByDescending(p => p.Product.DiscountEnd).ThenBy(p => p.Product.Name).ToListAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var product = await Products.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id);
        if (product is null) return NotFound("Product not found.");

        return View(new AdminDiscountForm
        {
            Product = product,
            Percent = product.DiscountPercent,
            Start = AdminDiscountForm.LocalTime(product.DiscountStart),
            End = AdminDiscountForm.LocalTime(product.DiscountEnd)
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit([FromRoute] int id, [FromForm] AdminDiscountForm model)
    {
        var product = await Products.SingleOrDefaultAsync(p => p.Id == id);
        if (product is null) return NotFound("Product not found.");
        model.Product = product;
        if (!ModelState.IsValid) return View(model);

        product.DiscountPercent = model.Percent;
        product.DiscountStart = model.StartUtc();
        product.DiscountEnd = model.EndUtc();
        await db.SaveChangesAsync();
        TempData["Success"] = "Discount saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Remove([FromRoute] int id)
    {
        var product = await Products.SingleOrDefaultAsync(p => p.Id == id);
        if (product is null) return NotFound("Product not found.");
        product.DiscountPercent = null;
        product.DiscountStart = product.DiscountEnd = null;
        await db.SaveChangesAsync();
        TempData["Success"] = "Discount removed.";
        return RedirectToAction(nameof(Index));
    }
}
