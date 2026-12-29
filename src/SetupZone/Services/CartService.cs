using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SetupZone.Data;
using SetupZone.Models;
using SetupZone.ViewModels;

namespace SetupZone.Services;

public class CartService(ShopDbContext db, PricingService pricing)
{
    private IQueryable<CartItem> Items(string customerId) =>
        db.CartItems.Where(i => i.Cart.CustomerId == customerId);

    public Task<long> CountAsync(string customerId) =>
        Items(customerId).SumAsync(i => (long)i.Quantity);

    public async Task<CartViewModel> ReadAsync(string customerId)
    {
        // The left join retains a removable row when the public product filter hides its details.
        var offers = pricing.WithPrices(db.Products.AsNoTracking());
        var lines = await (from item in Items(customerId)
                           join offer in offers on item.ProductId equals offer.Product.Id into matches
                           from offer in matches.DefaultIfEmpty()
                           orderby item.ProductId
                           select new CartLine(item.ProductId, item.Quantity,
                               offer.Product == null ? null : offer)).ToListAsync();
        return new CartViewModel { Lines = lines };
    }

    public Task<PricedProduct?> FindOfferAsync(int productId) =>
        pricing.WithPrices(db.Products.AsNoTracking()).SingleOrDefaultAsync(p => p.Product.Id == productId);

    public async Task<string?> ChangeAsync(string customerId, int productId, int quantity, bool add)
    {
        if (quantity < 1) return "Enter a whole number of at least one.";

        // Unique keys protect the first insert. CartItem.Quantity has [ConcurrencyCheck] for later edits.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var stock = await db.Products.Where(p => p.Id == productId)
                .Select(p => (int?)p.StockQuantity).SingleOrDefaultAsync();
            if (stock is null) return "This product is no longer available.";
            if (stock == 0) return "This product is out of stock.";

            var cart = await db.Carts.Include(c => c.Items.Where(i => i.ProductId == productId))
                .SingleOrDefaultAsync(c => c.CustomerId == customerId);
            var item = cart?.Items.SingleOrDefault();
            if (!add && item is null) return "This product is not in your cart.";

            var requested = add ? (long)quantity + (item?.Quantity ?? 0) : quantity;
            if (requested > stock)
                return $"Only {stock} in stock. You currently have {item?.Quantity ?? 0} in your cart.";

            if (cart is null)
            {
                cart = new Cart { CustomerId = customerId };
                db.Carts.Add(cart);
            }
            if (item is null)
                cart.Items.Add(new CartItem { ProductId = productId, Quantity = quantity });
            else
                item.Quantity = (int)requested;

            try
            {
                await db.SaveChangesAsync();
                return null;
            }
            catch (DbUpdateException error) when (error is DbUpdateConcurrencyException ||
                error.InnerException is SqlException { Number: 2601 or 2627 })
            {
                db.ChangeTracker.Clear();
                if (!add) break;
            }
        }
        return "Your cart changed in another tab. Check the quantities and try again.";
    }

    public Task<int> RemoveAsync(string customerId, int productId) =>
        Items(customerId).Where(i => i.ProductId == productId).ExecuteDeleteAsync();

    public Task<int> ClearAsync(string customerId) => Items(customerId).ExecuteDeleteAsync();
}
