using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SetupZone.Data;
using SetupZone.Models;
using SetupZone.ViewModels;

namespace SetupZone.Controllers;

[Authorize(Roles = ShopRoles.Administrator)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdminCategoriesController(ShopDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var rows = await db.Categories.IgnoreQueryFilters()
            .OrderBy(c => c.Name)
            .Select(c => new AdminCategoryRow(c.Id, c.Name,
                c.Products.Count(p => !p.IsDeleted), c.Products.Count(p => p.IsDeleted)))
            .ToListAsync();
        return View(rows);
    }

    [HttpGet]
    public IActionResult Create() => View("Form", new AdminCategoryForm());

    [HttpPost]
    public Task<IActionResult> Create([FromForm] AdminCategoryForm model) =>
        SaveAsync(new Category(), model);

    [HttpGet]
    public async Task<IActionResult> Edit([FromRoute] int id)
    {
        var category = await db.Categories.FindAsync(id);
        if (category is null) return NotFound("Category not found.");
        return View("Form", new AdminCategoryForm { Id = id, Name = category.Name });
    }

    [HttpPost]
    public async Task<IActionResult> Edit([FromRoute] int id, [FromForm] AdminCategoryForm model)
    {
        var category = await db.Categories.FindAsync(id);
        if (category is null) return NotFound("Category not found.");
        model.Id = id;
        return await SaveAsync(category, model);
    }

    private async Task<IActionResult> SaveAsync(Category category, AdminCategoryForm model)
    {
        const string duplicate = "A category with this name already exists.";
        if (!ModelState.IsValid) return View("Form", model);

        var name = model.Name.Trim();
        if (await db.Categories.AnyAsync(c => c.Id != category.Id && c.Name == name))
        {
            ModelState.AddModelError(nameof(model.Name), duplicate);
            return View("Form", model);
        }

        category.Name = name;
        if (category.Id == 0) db.Categories.Add(category);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError(nameof(model.Name), duplicate);
            return View("Form", model);
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFound("The category no longer exists.");
        }

        TempData["Success"] = model.Id.HasValue ? "Category updated." : "Category created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete([FromRoute] int id)
    {
        // Keep the count check and deletion together if two admins delete at once.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            if (await db.Categories.CountAsync() <= AdminCategoryRow.MinimumCategories)
            {
                TempData["Error"] = $"Keep at least {AdminCategoryRow.MinimumCategories} categories.";
            }
            else if (await db.Products.IgnoreQueryFilters().AnyAsync(p => p.CategoryId == id))
            {
                TempData["Error"] = "This category still has linked products, including hidden or removed products.";
            }
            else
            {
                var deleted = await db.Categories.Where(c => c.Id == id).ExecuteDeleteAsync();
                if (deleted == 0) return NotFound("Category not found.");
                await transaction.CommitAsync();
                TempData["Success"] = "Category deleted.";
            }
        }
        catch (SqlException ex) when (ex.Number is 547 or 1205)
        {
            TempData["Error"] = "The catalog changed during deletion. Check the category and try again.";
        }

        return RedirectToAction(nameof(Index));
    }
}
