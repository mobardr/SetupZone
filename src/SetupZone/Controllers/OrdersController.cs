using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SetupZone.Data;
using SetupZone.Models;
using SetupZone.Services;

namespace SetupZone.Controllers;

[Authorize(Roles = ShopRoles.Customer), RequireHttps]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class OrdersController(ShopDbContext db, UserManager<ApplicationUser> users, CancellationService cancellations) : Controller
{
    private IQueryable<Order> MyOrders()
    {
        var owner = users.GetUserId(User);
        return db.Orders.AsNoTracking().Include(o => o.Items).Where(o => o.CustomerId == owner);
    }

    private async Task SetReviewLinksAsync(IEnumerable<Order> orders)
    {
        var ids = orders.Where(o => o.Status == OrderStatus.Delivered && o.PaymentSucceeded)
            .SelectMany(o => o.Items).Select(i => i.ProductId).Distinct().ToArray();
        if (ids.Length > 0)
            ViewData["ReviewableProducts"] = await db.Products.Where(p => ids.Contains(p.Id)).Select(p => p.Id).ToHashSetAsync();
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var orders = await MyOrders().OrderByDescending(o => o.PurchasedAt).ToListAsync();
        await SetReviewLinksAsync(orders);
        return View(orders);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var order = await MyOrders().SingleOrDefaultAsync(o => o.Id == id);
        if (order != null) await SetReviewLinksAsync([order]);
        return order is null ? NotFound("Order not found.") : View(order);
    }

    [HttpGet]
    public async Task<IActionResult> Success(int id)
    {
        var order = await MyOrders().SingleOrDefaultAsync(o => o.Id == id && o.PaymentSucceeded);
        if (order?.Status == OrderStatus.Cancelled) return RedirectToAction(nameof(Details), new { id });
        return order is null ? NotFound("Order not found.") : View(order);
    }

    [HttpPost]
    public async Task<IActionResult> Cancel([FromRoute] int id, [FromForm] string? reason)
    {
        if (!await MyOrders().AnyAsync(o => o.Id == id)) return NotFound("Order not found.");
        var error = !ModelState.IsValid || reason?.Length > 500
            ? "Use no more than 500 characters for your cancellation reason."
            : await cancellations.CancelAsync(id, users.GetUserId(User)!, reason?.Trim());
        TempData[error == null ? "ShopSuccess" : "ShopError"] =
            error ?? $"Order #{id} cancelled. Your simulated payment was refunded.";
        return RedirectToAction(nameof(Details), new { id });
    }
}
