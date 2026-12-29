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
public class AdminController(ShopDbContext db, PricingService pricing) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var products = db.Products.AsNoTracking().IgnoreQueryFilters().Where(p => !p.IsDeleted);
        var empty = products.Where(p => p.StockQuantity == 0);
        var paid = db.Sales;
        var cancelled = db.Orders.Where(o => o.Status == OrderStatus.Cancelled);
        var customers = from membership in db.UserRoles
                        join role in db.Roles on membership.RoleId equals role.Id
                        where role.Name == ShopRoles.Customer
                        select membership.UserId;

        return View(new AdminDashboardViewModel
        {
            TotalProducts = await products.CountAsync(),
            OrderCount = await paid.CountAsync(),
            PendingOrders = await paid.CountAsync(o => o.Status == OrderStatus.Pending),
            Sales = await paid.SumAsync(o => o.Total),
            UnitsSold = await db.SoldItems.SumAsync(i => (long)i.Quantity),
            CancelledOrders = await cancelled.CountAsync(),
            Refunded = await cancelled.SumAsync(o => o.RefundedAmount) ?? 0,
            LatestCancellation = await cancelled.MaxAsync(o => o.CancelledAt),
            VisibleProducts = await products.CountAsync(p => p.IsVisible),
            OutOfStock = await empty.CountAsync(),
            Categories = await db.Categories.CountAsync(),
            Customers = await customers.CountAsync(),
            ActiveDiscounts = await pricing.WithPrices(products).CountAsync(p => p.ActivePercent != null),
            RestockList = await empty.OrderBy(p => p.Name).Take(5).ToListAsync()
        });
    }
}
