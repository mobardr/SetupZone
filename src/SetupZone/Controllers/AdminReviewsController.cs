using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SetupZone.Data;
using SetupZone.Models;
using SetupZone.ViewModels;

namespace SetupZone.Controllers;

[Authorize(Roles = ShopRoles.Administrator), RequireHttps]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdminReviewsController(ShopDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var reviews = from r in db.ProductReviews
                      join p in db.Products.IgnoreQueryFilters() on r.ProductId equals p.Id
                      orderby r.UpdatedAt descending, r.Id descending
                      select new ModerationRow(r.Id, p.Name, r.Rating, r.Comment, r.UpdatedAt, r.IsHidden);
        return View(await reviews.ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> Moderate([FromRoute] int id, [FromForm] bool? hide)
    {
        if (hide == null || !ModelState.IsValid) return BadRequest("Select a valid moderation action.");
        var count = await db.ProductReviews.Where(r => r.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsHidden, hide.Value));
        if (count == 0) return NotFound("Review not found.");
        TempData["Success"] = hide.Value ? "Review hidden from the store." : "Review published.";
        return RedirectToAction(nameof(Index));
    }
}
