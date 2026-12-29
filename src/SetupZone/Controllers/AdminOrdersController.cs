using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SetupZone.Data;
using SetupZone.Models;
using SetupZone.ViewModels;

namespace SetupZone.Controllers;

[Authorize(Roles = ShopRoles.Administrator), RequireHttps]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdminOrdersController(ShopDbContext db) : Controller
{
    private IQueryable<AdminOrderRow> WithCustomer(IQueryable<Order> orders) =>
        from order in orders.AsNoTracking()
        join customer in db.Users on order.CustomerId equals customer.Id
        select new AdminOrderRow(order, customer.FirstName + " " + customer.LastName, customer.Email);

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] AdminOrdersViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var orders = db.Orders.AsQueryable();
        if (model.Status.HasValue)
            orders = orders.Where(o => o.Status == model.Status);
        if (!string.IsNullOrWhiteSpace(model.CustomerId))
            orders = orders.Where(o => o.CustomerId == model.CustomerId);
        if (!string.IsNullOrWhiteSpace(model.Search))
        {
            var term = model.Search.Trim();
            int.TryParse(term.TrimStart('#'), out var number);
            var matchingCustomers = db.Users.Where(u => (u.FirstName + " " + u.LastName).Contains(term)
                || (u.Email != null && u.Email.Contains(term))).Select(u => u.Id);
            orders = orders.Where(o => o.Id == number || matchingCustomers.Contains(o.CustomerId)
                || o.Items.Any(i => i.ProductName.Contains(term)));
        }
        model.Orders = await WithCustomer(orders.OrderByDescending(o => o.PurchasedAt)).ToListAsync();
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var row = await WithCustomer(db.Orders.Include(o => o.Items).Where(o => o.Id == id)).SingleOrDefaultAsync();
        return row is null ? NotFound("Order not found.") : View(row);
    }

    [HttpPost]
    public async Task<IActionResult> UpdateStatus([FromRoute] int id, [FromForm] string? status)
    {
        var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == id);
        if (order is null) return NotFound("Order not found.");
        if (!Enum.TryParse<OrderStatus>(status, out var next) || next.ToString() != status ||
            !Enum.IsDefined(next) || next == OrderStatus.Cancelled)
        {
            TempData["Error"] = "Select a valid order status.";
        }
        else if (order.Status is OrderStatus.Delivered or OrderStatus.Cancelled ||
                 (order.Status == OrderStatus.Shipped && next != OrderStatus.Delivered))
        {
            TempData["Error"] = "A shipped order can only move to Delivered. Completed and cancelled orders are final.";
        }
        else
        {
            // A concurrent cancellation or shipment must win over an outdated admin form.
            var changed = await db.Orders.Where(o => o.Id == id && o.Status == order.Status)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, next));
            if (changed == 1)
                TempData["Success"] = $"Order #{id} updated to {next}.";
            else TempData["Error"] = "The order changed. Check its current status and try again.";
        }
        return RedirectToAction(nameof(Details), new { id });
    }
}
