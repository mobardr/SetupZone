using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SetupZone.Data;
using SetupZone.Models;
using SetupZone.ViewModels;

namespace SetupZone.Controllers;

[Authorize(Roles = ShopRoles.Administrator)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdminInventoryController(ShopDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] AdminInventoryViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var products = db.Products.AsNoTracking().IgnoreQueryFilters().Where(p => !p.IsDeleted);
        if (!string.IsNullOrWhiteSpace(model.Search))
        {
            var term = model.Search.Trim();
            products = products.Where(p => p.Name.Contains(term) || p.Sku.Contains(term));
        }
        if (model.Availability == "out-of-stock")
            products = products.Where(p => p.StockQuantity == 0);
        else if (model.Availability == "in-stock")
            products = products.Where(p => p.StockQuantity > 0);

        model.Products = await products.OrderBy(p => p.StockQuantity).ThenBy(p => p.Name).ToListAsync();
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Update([FromRoute] int id, [FromForm] AdminInventoryUpdate model,
        [FromQuery] string? search, [FromQuery] string? availability)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Choose a stock action and enter a whole number between 0 and 2,147,483,647.";
        }
        else if (model.Operation == "add" && model.Quantity == 0)
        {
            TempData["Error"] = "Add at least one unit. To clear stock, choose 'Set to' and enter zero.";
        }
        else
        {
            var product = db.Products.IgnoreQueryFilters().Where(p => p.Id == id && !p.IsDeleted);
            int changed;
            if (model.Operation == "add")
            {
                // Increment in SQL so concurrent deliveries both count and the total cannot overflow.
                changed = await product.Where(p => p.StockQuantity <= int.MaxValue - model.Quantity)
                    .ExecuteUpdateAsync(update => update.SetProperty(p => p.StockQuantity,
                        p => p.StockQuantity + model.Quantity));
            }
            else
            {
                changed = await product.ExecuteUpdateAsync(update =>
                    update.SetProperty(p => p.StockQuantity, model.Quantity));
            }

            if (changed == 0)
                TempData["Error"] = "The product no longer exists or the stock total would exceed 2,147,483,647.";
            else
                TempData["Success"] = "Stock updated.";
        }

        return RedirectToAction(nameof(Index), new { search, availability });
    }
}
