using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SetupZone.Data;
using SetupZone.Models;
using SetupZone.Services;
using SetupZone.ViewModels;

namespace SetupZone.Controllers;

[Authorize(Roles = ShopRoles.Administrator)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdminProductsController(ShopDbContext db, ProductImageStore images) : Controller
{
    private const string DuplicateSku = "This SKU is already in use, including hidden or removed products.";

    // Administrators can edit hidden items. Removed rows stay in the database for history.
    private IQueryable<Product> ManagedProducts => db.Products.IgnoreQueryFilters().Where(p => !p.IsDeleted);

    private Task<List<Category>> CategoriesAsync() => db.Categories.AsNoTracking().OrderBy(c => c.Name).ToListAsync();

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] AdminProductList model)
    {
        model.Categories = await CategoriesAsync();
        if (model.CategoryId.HasValue && !model.Categories.Any(c => c.Id == model.CategoryId))
            ModelState.AddModelError(nameof(model.CategoryId), "Select an existing category.");

        if (!ModelState.IsValid) return View(model);

        var query = ManagedProducts.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(model.Search))
        {
            var term = model.Search.Trim();
            query = query.Where(p => p.Sku.Contains(term) || p.Name.Contains(term) || p.Category.Name.Contains(term));
        }
        if (model.CategoryId.HasValue)
            query = query.Where(p => p.CategoryId == model.CategoryId);

        query = model.Status switch
        {
            "visible" => query.Where(p => p.IsVisible),
            "hidden" => query.Where(p => !p.IsVisible),
            "out-of-stock" => query.Where(p => p.StockQuantity == 0),
            _ => query
        };

        model.Products = await query.Include(p => p.Category).OrderBy(p => p.Name).ThenBy(p => p.Id).ToListAsync();
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        return View("Form", new AdminProductForm { Categories = await CategoriesAsync() });
    }

    [HttpPost, RequestSizeLimit(5 * 1024 * 1024)]
    public Task<IActionResult> Create([FromForm] AdminProductForm model) => SaveAsync(model, new Product());

    [HttpGet]
    public async Task<IActionResult> Edit([FromRoute] int id)
    {
        var product = await ManagedProducts.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id);
        if (product is null) return NotFound("Product not found.");

        return View("Form", new AdminProductForm
        {
            Id = id,
            Sku = product.Sku,
            Name = product.Name,
            CategoryId = product.CategoryId,
            Price = product.Price,
            StockQuantity = product.StockQuantity,
            OriginalStockQuantity = product.StockQuantity,
            Description = product.Description,
            Specifications = product.Specifications,
            IsVisible = product.IsVisible,
            ImageChoice = "keep",
            CurrentImagePath = product.ImagePath,
            CurrentImageTile = product.ImageTile,
            Categories = await CategoriesAsync()
        });
    }

    [HttpPost, RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<IActionResult> Edit([FromRoute] int id, [FromForm] AdminProductForm model)
    {
        var product = await ManagedProducts.SingleOrDefaultAsync(p => p.Id == id);
        if (product is null) return NotFound("Product not found.");

        model.Id = id;
        model.CurrentImagePath = product.ImagePath;
        model.CurrentImageTile = product.ImageTile;
        if (model.Sku != product.Sku)
        {
            ModelState.Remove(nameof(model.Sku));
            ModelState.AddModelError(nameof(model.Sku), "The SKU cannot be changed after creation.");
            model.Sku = product.Sku;
        }
        return await SaveAsync(model, product);
    }

    private async Task<IActionResult> SaveAsync(AdminProductForm model, Product product)
    {
        model.Categories = await CategoriesAsync();
        if (model.CategoryId.HasValue && !model.Categories.Any(c => c.Id == model.CategoryId))
            ModelState.AddModelError(nameof(model.CategoryId), "Select an existing category.");

        var adding = product.Id == 0;
        if (!adding && model.OriginalStockQuantity is null)
            ModelState.AddModelError(string.Empty, "Reopen this product to check the current stock before saving.");
        var sku = model.Sku?.Trim().ToUpperInvariant();
        if (adding && await db.Products.IgnoreQueryFilters().AnyAsync(p => p.Sku == sku))
            ModelState.AddModelError(nameof(model.Sku), DuplicateSku);

        var photo = AdminProductImage.Gallery.SingleOrDefault(image => image.Key == model.ImageChoice);
        var keep = !adding && (model.ImageChoice is null or "keep");
        if (model.Upload is null && !keep && photo is null)
            ModelState.AddModelError(nameof(model.ImageChoice), "Select a product image or upload one.");

        if (!ModelState.IsValid) return View("Form", model);

        string? newUpload = null;
        if (model.Upload is not null)
        {
            try
            {
                newUpload = await images.SaveAsync(model.Upload);
                product.ImagePath = newUpload;
                product.ImageTile = null;
            }
            catch (InvalidDataException error)
            {
                ModelState.AddModelError(nameof(model.Upload), error.Message);
                return View("Form", model);
            }
        }
        else if (photo is not null)
        {
            product.ImagePath = photo.Path;
            product.ImageTile = photo.Tile;
        }

        product.Name = model.Name.Trim();
        product.CategoryId = model.CategoryId!.Value;
        product.Price = model.Price!.Value;
        product.Description = model.Description.Trim();
        product.Specifications = model.Specifications.Trim();
        product.IsVisible = model.IsVisible;
        if (adding)
        {
            product.StockQuantity = model.StockQuantity!.Value;
            product.Sku = sku!;
            db.Products.Add(product);
        }

        // A price-only edit must never undo a sale made while the form was open.
        var changeStock = !adding && model.StockQuantity != model.OriginalStockQuantity;
        await using var transaction = changeStock ? await db.Database.BeginTransactionAsync() : null;
        try
        {
            if (changeStock)
            {
                var changed = await ManagedProducts
                    .Where(p => p.Id == product.Id && p.StockQuantity == model.OriginalStockQuantity)
                    .ExecuteUpdateAsync(set => set.SetProperty(p => p.StockQuantity, model.StockQuantity!.Value));
                if (changed == 0)
                {
                    if (newUpload is not null) images.DeleteUpload(newUpload);
                    ModelState.AddModelError(nameof(model.StockQuantity),
                        "Stock changed while you were editing. Reopen the product and check the new quantity.");
                    return View("Form", model);
                }
            }
            await db.SaveChangesAsync();
            if (transaction is not null) await transaction.CommitAsync();
        }
        catch (DbUpdateException error)
        {
            if (newUpload is not null) images.DeleteUpload(newUpload);
            if (error.InnerException is SqlException { Number: 2601 or 2627 })
                ModelState.AddModelError(nameof(model.Sku), DuplicateSku);
            else
                ModelState.AddModelError(string.Empty, "Could not save this product. Check the category and try again.");
            return View("Form", model);
        }

        TempData["Success"] = adding ? "Product added." : "Product updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> SetVisibility([FromRoute] int id, [FromForm] bool? visible)
    {
        if (!visible.HasValue) return BadRequest("Choose a valid visibility setting.");
        var product = await ManagedProducts.SingleOrDefaultAsync(p => p.Id == id);
        if (product is null) return NotFound("Product not found.");

        product.IsVisible = visible.Value;
        await db.SaveChangesAsync();
        TempData["Success"] = product.IsVisible ? "Product visible in the store." : "Product hidden from the store.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Remove([FromRoute] int id)
    {
        var product = await ManagedProducts.SingleOrDefaultAsync(p => p.Id == id);
        if (product is null) return NotFound("Product not found.");

        product.IsDeleted = true;
        product.IsVisible = false;
        await db.SaveChangesAsync();
        TempData["Success"] = "Product removed. Its record is saved for order history.";
        return RedirectToAction(nameof(Index));
    }
}
