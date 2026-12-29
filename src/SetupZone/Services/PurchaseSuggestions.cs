namespace SetupZone.Services;

public static class PurchaseSuggestions
{
    // Prefer complementary categories and shared preferences, without claiming compatibility.
    private static readonly string[] Preferences = ["Bluetooth", "2.4 GHz", "USB-C", "black", "white", "RGB"];

    public static List<PricedProduct> Rank(List<PricedProduct> matches, List<PricedProduct> owned)
    {
        var categories = owned.Select(p => p.Product.Category.Name.ToLowerInvariant()).ToHashSet();
        var related = new HashSet<string>();
        foreach (var category in categories)
        {
            string[] complements = category switch
            {
                "keyboards" => ["mice", "headsets"],
                "mice" => ["keyboards", "headsets"],
                "monitors" => ["keyboards", "mice", "audio"],
                "audio" => ["headsets", "monitors"],
                "headsets" => ["audio", "keyboards", "mice"],
                "chairs" => ["monitors", "keyboards"],
                _ => []
            };
            related.UnionWith(complements);
        }

        bool Has(PricedProduct p, string trait) =>
            p.Product.Specifications.Contains(trait, StringComparison.OrdinalIgnoreCase);
        var traits = Preferences.Where(t => owned.Any(p => Has(p, t))).ToArray();
        var complementsOnly = matches.Where(p => related.Contains(p.Product.Category.Name.ToLowerInvariant())
            && !categories.Contains(p.Product.Category.Name.ToLowerInvariant())).ToList();
        var pool = complementsOnly.Count > 0 ? complementsOnly : matches;
        return pool.OrderByDescending(p => traits.Count(t => Has(p, t))).ToList();
    }
}
