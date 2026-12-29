using Microsoft.EntityFrameworkCore;
using SetupZone.Data;
using System.Globalization;
using System.Text.RegularExpressions;

namespace SetupZone.Services;

public record ChatProduct(int Id, string Name, string ImagePath, int? ImageTile, decimal Price,
    decimal? OriginalPrice, int Stock, string[] Specifications, string Reason, string? Sku = null,
    string? Highlight = null);
public record ChatAnswer(string Message, ChatProduct[] Products, bool Comparison = false,
    ComparisonRow[]? Rows = null, int? RecommendedId = null,
    int? ConversationId = null, int? MessageId = null, string? Context = null,
    int? Quantity = null, decimal? Total = null, string Language = "en");

public class ShoppingAssistant(ShopDbContext db, PricingService pricing, RecommendationService recommendations)
{
    private static readonly ChatAnswer NoMatch = new(
        "I couldn't find any suitable products for those requirements. Try changing a feature or budget.", []);

    private IQueryable<PricedProduct> PublicCatalog() => pricing.WithPrices(
        db.Products.AsNoTracking().Include(p => p.Category), DateTimeOffset.UtcNow);

    public async Task<ChatAnswer> AskAsync(string question, CancellationToken token, string? customerId = null)
    {
        // The catalog is small. Match its current names, categories and free-text specifications locally.
        var catalog = await PublicCatalog().OrderBy(p => p.Product.Id).ToListAsync(token);
        question = Regex.Replace(question,
            @"\b(?:based on (?:my )?(?:past |previous |successful )?(?:purchases|orders|purchase history|what i bought)|(?:to )?(?:complement|go with|goes with) (?:my )?(?:previous purchases|purchases|last purchase|last order|what i bought)|personalized|complementary|next)\b",
            " ", RegexOptions.IgnoreCase);
        var query = new CatalogQuestion(question, catalog);
        if (query.Compare && query.NamedIds.Count != 2)
            return new("Please identify two different products. If a name matches several models, include the variant or SKU.", []);

        var matches = catalog.Where(query.Matches).ToList();
        if (matches.Count == 0 || (query.Compare && matches.Count != 2))
        {
            if (query.Lookup && query.Features.Length > 0 && !query.HasBudget)
                return new("That specification is unavailable in the listed product details.", []);
            return NoMatch;
        }
        var personalized = false;
        if (customerId != null && query.NamedIds.Count == 0 && !query.Bundle)
        {
            // Only use purchases locally. The provider never gets order records or a profile.
            var bought = await db.SoldItems.AsNoTracking()
                .Where(i => i.Order.CustomerId == customerId)
                .Select(i => i.ProductId).Distinct().ToListAsync(token);
            if (bought.Count > 0)
            {
                var owned = catalog.Where(p => bought.Contains(p.Product.Id)).ToList();
                var newChoices = matches.Where(p => !bought.Contains(p.Product.Id)).ToList();
                if (newChoices.Count > 0 && !query.Cheapest)
                {
                    personalized = true;
                    matches = PurchaseSuggestions.Rank(newChoices, owned);
                }
            }
        }
        if (query.Cheapest && !query.Bundle)
        {
            var minimum = matches.Min(p => p.EffectivePrice);
            matches = matches.Where(p => p.EffectivePrice == minimum).ToList();
        }

        var mode = query.Compare ? "comparison" : query.Lookup ? "lookup" : query.Bundle ? "bundle" : "recommendation";
        if (query.Broad && query.Purpose is { } purpose)
            matches = matches.OrderByDescending(purpose.Relevance).ToList();
        var candidates = matches.Take(personalized ? 6 : 30).ToList();
        int[][]? options = null;
        if (query.Bundle)
        {
            options = BundleOptions(query, candidates);
            if (options.Length == 0)
                return new("I couldn't find a complete bundle of two or three items that meets your requirements and total budget.", []);
            var included = options.SelectMany(option => option).ToHashSet();
            candidates = candidates.Where(p => included.Contains(p.Product.Id)).ToList();
        }
        // Rebuild the request from resolved catalog facts. No free text or chat logs go to the provider.
        var prompt = query.Compare
            ? "Compare " + string.Join(" and ", query.NamedIds.Select(id => candidates.Single(p => p.Product.Id == id).Product.Name))
            : $"{mode}: {string.Join(", ", candidates.Select(p => p.Product.Category.Name).Distinct())}. " +
              $"Requested catalog features: {string.Join(" ", query.Features.Where(f => candidates.Any(p => p.Product.Specifications.Contains(f, StringComparison.OrdinalIgnoreCase))))}. " +
              "The server has already applied the requested price and stock limits.";
        var ids = await recommendations.SelectAsync(prompt, mode, candidates, token, query.Purpose?.Name, options);
        if (options != null && !options.Any(option => option.ToHashSet().SetEquals(ids))) return NoMatch;
        var allowed = candidates.Select(p => p.Product.Id).Intersect(ids).ToArray();
        if (allowed.Length == 0) return NoMatch;

        // A product, stock level or discount may have changed during the external request.
        var current = await PublicCatalog().Where(p => allowed.Contains(p.Product.Id)).ToListAsync(token);
        var verified = current.Where(query.Matches)
            .Where(p => candidates.Any(old => old.Product.Id == p.Product.Id && old.Product.Name == p.Product.Name
                && old.Product.Sku == p.Product.Sku && old.Product.Specifications == p.Product.Specifications
                && old.Product.Description == p.Product.Description && old.Product.Category.Name == p.Product.Category.Name
                && (!query.Cheapest || old.EffectivePrice == p.EffectivePrice)))
            .ToDictionary(p => p.Product.Id);
        // Never return a partial kit if an item disappeared or its price changed during the AI call.
        if (query.Bundle && (verified.Count != ids.Length || !query.CompleteBundle(verified.Values.ToList())))
            return new("This bundle is no longer available within your requirements. Please try again.", []);
        IEnumerable<int> order = query.Compare ? query.NamedIds : ids;
        var results = order.Where(verified.ContainsKey).Take(3).Select(id => Card(verified[id], query)).ToArray();
        if (results.Length == 0 || (query.Compare && results.Length != 2)) return NoMatch;
        if (query.Compare) return ProductComparison.Build(results, query, ids.First(verified.ContainsKey));
        if (query.Bundle)
            return new($"These {results.Length} items cost {Money(results.Sum(p => p.Price))} in total.", results);

        var first = results[0];
        var message = query.Lookup
            ? $"{first.Name} costs {Money(first.Price)} and is " +
                (first.Stock == 0 ? "out of stock." : $"in stock ({first.Stock} available).")
            : results.Length == 1 ? "I found one match in stock." : $"I found {results.Length} matches in stock.";
        if (query.Lookup && query.RequestedSpecification(first.Specifications) is string spec)
            message = $"{first.Name} lists {spec}. " + message;
        if (!query.Lookup && results.Length > 1 && query.HasBudget)
            message += " These are separate options, each within your budget.";
        if (personalized) message += " I prioritized new options based on your previous purchases.";
        return new(message, results);
    }

    // At most 30 candidates. Give the model only combinations whose whole price is valid.
    private static int[][] BundleOptions(CatalogQuestion query, List<PricedProduct> products)
    {
        var options = new List<PricedProduct[]>();
        for (int i = 0; i < products.Count; i++)
        for (int j = i + 1; j < products.Count; j++)
        {
            PricedProduct[] pair = [products[i], products[j]];
            if (query.CompleteBundle(pair)) options.Add(pair);
            for (int k = j + 1; k < products.Count; k++)
            {
                PricedProduct[] triple = [products[i], products[j], products[k]];
                if (query.CompleteBundle(triple)) options.Add(triple);
            }
        }
        var sorted = query.Cheapest
            ? options.OrderBy(set => set.Sum(p => p.EffectivePrice)).Take(1)
            : options.OrderByDescending(set => set.Length).ThenBy(set => set.Sum(p => p.EffectivePrice)).Take(20);
        return sorted.Select(set => set.Select(p => p.Product.Id).ToArray()).ToArray();
    }

    private static string Money(decimal amount) => "₪" + amount.ToString("#,##0.##", CultureInfo.InvariantCulture);

    internal static ChatProduct Card(PricedProduct row, CatalogQuestion query)
    {
        var p = row.Product;
        var path = Regex.IsMatch(p.ImagePath, @"^/images/[a-zA-Z0-9_-]+\.(?:png|jpe?g|webp)\z")
            ? p.ImagePath : "";
        var specs = p.Specifications.Split([',', ';', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        // Only catalog text is shown. No model-written explanation or price reaches the browser.
        var reason = p.Description.Length <= 170 ? p.Description : p.Description[..167] + "...";
        if (!query.Lookup && !query.Compare)
        {
            if (query.RequestedSpecification(specs) is string spec)
                reason = $"Matches your feature request with {spec}. " + reason;
            else if (query.Purpose?.Highlight(specs) is string highlight)
                reason = $"For {query.Purpose.Name}, consider this feature — {highlight}. " + reason;
            if (query.HasBudget && !query.Bundle) reason = "Within your budget. " + reason;
        }
        return new(p.Id, p.Name, path, p.ImageTile, decimal.Round(row.EffectivePrice, 2),
            row.ActivePercent.HasValue ? p.Price : null, p.StockQuantity, specs, reason, p.Sku,
            query.RequestedSpecification(specs) ?? query.Purpose?.Highlight(specs));
    }

}
