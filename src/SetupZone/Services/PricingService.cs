using SetupZone.Models;

namespace SetupZone.Services;

// One instant per request keeps the displayed price, filters and sort order in sync.
public class PricingService
{
    public DateTimeOffset Now { get; } = DateTimeOffset.UtcNow;

    public IQueryable<PricedProduct> WithPrices(IQueryable<Product> products, DateTimeOffset? asOf = null)
    {
        var now = asOf ?? Now;
        return from product in products
               let percent = product.DiscountStart <= now && now < product.DiscountEnd
                   ? product.DiscountPercent : null
               select new PricedProduct
               {
                   Product = product,
                   ActivePercent = percent,
                   EffectivePrice = percent.HasValue
                       ? Math.Round(product.Price * (100m - percent.Value) / 100m, 2)
                       : product.Price
               };
    }
}

public class PricedProduct
{
    public required Product Product { get; init; }
    public decimal? ActivePercent { get; init; }
    public decimal EffectivePrice { get; init; }
}
