using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SetupZone.Data;
using SetupZone.Models;
using SetupZone.ViewModels;

namespace SetupZone.Controllers;

[Authorize(Roles = ShopRoles.Administrator)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdminCustomersController(ShopDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] AdminCustomerViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var customers = from user in db.Users
                        join membership in db.UserRoles on user.Id equals membership.UserId
                        join role in db.Roles on membership.RoleId equals role.Id
                        where role.Name == ShopRoles.Customer
                        select user;

        if (!string.IsNullOrWhiteSpace(model.Search))
        {
            var term = model.Search.Trim();
            customers = customers.Where(user =>
                (user.FirstName + " " + user.LastName).Contains(term) ||
                (user.Email != null && user.Email.Contains(term)));
        }

        model.Customers = await customers
            .OrderBy(user => user.LastName).ThenBy(user => user.FirstName)
            .Select(user => new AdminCustomerRow(user.Id, user.FirstName, user.LastName, user.Email))
            .ToListAsync();
        return View(model);
    }
}
