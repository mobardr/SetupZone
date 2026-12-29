using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SetupZone.Data;
using SetupZone.Models;
using SetupZone.ViewModels;

namespace SetupZone.Controllers;

[Authorize(Roles = ShopRoles.Customer), RequireHttps]
public class ReviewsController(ShopDbContext db) : Controller
{
    private string CustomerId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private const string Duplicate = "You've already reviewed this product. Edit your review instead.";

    private IActionResult Result(int productId, string message, bool error = false)
    {
        TempData[error ? "ShopError" : "ShopSuccess"] = message;
        return RedirectToAction("Details", "Products", new { id = productId });
    }

    [HttpPost]
    public Task<IActionResult> Create([FromRoute] int id, [FromForm] ReviewForm form) =>
        SaveAsync(id, form, null);

    [HttpPost]
    public async Task<IActionResult> Edit([FromRoute] int id, [FromForm] ReviewForm form)
    {
        var review = await db.ProductReviews.SingleOrDefaultAsync(r => r.Id == id && r.CustomerId == CustomerId);
        return review == null ? NotFound("Review not found.") : await SaveAsync(review.ProductId, form, review);
    }

    private async Task<IActionResult> SaveAsync(int productId, ReviewForm form, ProductReview? review)
    {
        if (!await db.Products.AnyAsync(p => p.Id == productId)) return NotFound("Product not found.");
        if (!await db.HasReceivedAsync(CustomerId, productId))
            return Result(productId, "You can review this product after your paid order is delivered.", true);
        if (!ModelState.IsValid)
            return Result(productId, "Choose 1 to 5 stars and use no more than 1,500 characters.", true);

        var creating = review == null;
        if (creating && await db.ProductReviews.AnyAsync(r => r.ProductId == productId && r.CustomerId == CustomerId))
            return Result(productId, Duplicate, true);

        review ??= new ProductReview { ProductId = productId, CustomerId = CustomerId };
        review.Rating = form.Rating!.Value;
        review.Comment = form.Comment?.Trim();
        review.UpdatedAt = DateTimeOffset.UtcNow;
        if (creating) db.ProductReviews.Add(review);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Result(productId, Duplicate, true);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result(productId, "This review was removed in another tab.", true);
        }
        return Result(productId, creating ? "Thanks for reviewing this product." : "Your review was updated.");
    }

    [HttpPost]
    public async Task<IActionResult> Delete([FromRoute] int id)
    {
        var mine = db.ProductReviews.Where(r => r.Id == id && r.CustomerId == CustomerId);
        var productId = await mine.Select(r => r.ProductId).SingleOrDefaultAsync();
        if (productId == 0 || await mine.ExecuteDeleteAsync() == 0) return NotFound("Review not found.");
        return Result(productId, "Your review was deleted.");
    }
}
