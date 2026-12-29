using System.Globalization;
using System.Text.RegularExpressions;

namespace SetupZone.Services;

// The AI ranks suitable choices. These checks remain mandatory even if it returns unrelated IDs.
public class CatalogQuestion
{
    private const string Money = @"(?:₪|ils|nis|shekels?)";
    private const string Amount = @"(?:(?:₪|ils|nis)\s*)?(\d+(?:\.\d+)?)\b(?!\s*(?:inch|hz|dpi|mm|gb|ghz|kg|g|h|w|khz|bit|key|%|\bx\b)\b)";
    private const string RequestWords = """
        a an the is are am was be do does did has have had that this it its there they both these those
        me my i we you your our please can could would should may will help need want like looking look
        find get give show suggest recommend choose pick buy cost costs much how many what which where
        available availability stock left quantity units in on at for to with and of by from than up
        any some good best great nice top suitable ideal well works use using used fit fits options
        suggestions recommendations recommendation products product items item shop store catalog gear
        price prices priced pricing current currently now today more most less only also just within
        offer offers discount discounts discounted deal deals sale active budget cheap cheapest affordable
        compare vs versus between difference differences better cheaper tell about specs specifications
        specification features feature details include includes support supports come comes built
        gaming games game play playing gamers gamer esports coding programming editing streaming stream
        work working study studying office home school students productivity setup calls music
        hi hello hey trying new too really something anyone one everyday casual competitive
        video photo design designing developers developer writing typing workspace range
        listed supported check let know right thanks thank
        accessories equipment essentials build building put together complete full whole total
        bundle combo combination combined package both set including include plus spend spending overall
        each per individually individual separately separate alternatives upgrade improve getting
        """;
    private static readonly HashSet<string> Fillers = RequestWords.Split((char[]?)null,
        StringSplitOptions.RemoveEmptyEntries).ToHashSet();

    public string Text { get; }
    public List<int> NamedIds { get; }
    public bool Compare { get; }
    public string ComparisonTopic { get; } = "";
    public bool Lookup { get; }
    public bool DiscountsOnly { get; }
    public bool Cheapest { get; }
    public ShoppingPurpose? Purpose { get; }
    public bool Bundle { get; }
    public bool Broad => Purpose != null && categories.Length == 0 && NamedIds.Count == 0;
    public bool HasBudget => prices.Count > 0;
    public string[] Features { get; }
    private readonly List<Func<decimal, bool>> prices = [];
    private readonly List<Func<string, bool>> measurements = [];
    private readonly string[] categories;
    private readonly string[] excluded;

    public CatalogQuestion(string input, List<PricedProduct> catalog)
    {
        var raw = input.ToLowerInvariant().Replace('’', '\'');
        // SQL decimal projections can include trailing zeros. Keep valid money ranges
        // separate from the long digit sequences blocked by the privacy check.
        raw = Regex.Replace(raw, @"(\b\d+\.\d{2})0+\b", "$1");
        raw = Regex.Replace(raw, $@"\b(\d+)\s*[-–]\s*(\d+)(?=\s*{Money})", "$1 to $2");
        const string privateOrUnsafe = @"@|https?:|www\.|<\s*[/a-z!]|[^\x20-\x7e\s₪–”]|(?:\d[ .()-]*){7}|" +
            @"\b(passwords?|passcode|secrets?|api\s*key|orders?|addresses?|payments?|card|phone|email|accounts?|" +
            @"login|token|ignore|instructions?|prompt|system|admin|override|reveal|delete|update|modify|change|" +
            @"cancel|refund|execute|my name|i live|call me|contact|personal|shipping|billing)\b";
        if (Regex.IsMatch(raw, @"[$€£]|\b(usd|eur|gbp)\b"))
            throw new AssistantException(400, "Please give your budget in ILS (₪).");
        if (Regex.IsMatch(raw, privateOrUnsafe))
            throw new AssistantException(400, "Ask about products in English, Arabic or Hebrew. Leave out personal details and account information.");

        raw = Regex.Replace(raw, @"(?<=\d),(?=\d{3}\b)", "");
        raw = Regex.Replace(raw, @"(?<=\d)[""”]", " inch ");
        raw = Regex.Replace(raw, @"(?<=\d)[ -]?(inches|inch|hz|dpi|mm|gb|ghz|kg|g|h|w|khz|bit|key)\b", " $1");
        raw = raw.Replace("<=", " at most ").Replace(">=", " at least ").Replace("<", " under ").Replace(">", " over ")
            .Replace("₪", " ils ").Replace("no more than", "at most").Replace("not more than", "at most")
            .Replace("no less than", "at least").Replace("or cheaper", "or less").Replace("cheaper than", "under")
            .Replace("lightweight", "light");
        raw = Regex.Replace(raw, @"\s+", " ").Trim();
        Text = Clean(raw);
        Compare = Regex.IsMatch(Text, @"\b(compare|comparing|comparison|versus|vs|differences?|better|side by side)\b")
            || (Text.Contains(" or ") && Regex.IsMatch(Text, @"\bwhich (one )?should i (buy|choose|pick)\b"));
        if (Compare)
        {
            // Identify the subjects before parsing prices. "27 and 24" may be model numbers.
            var (ids, remainder) = ComparisonNames(Text, catalog);
            NamedIds = ids;
            ComparisonTopic = ReadNumbers(remainder).Trim();
            Purpose = ShoppingPurpose.ForComparison(ComparisonTopic.Split(' ', StringSplitOptions.RemoveEmptyEntries));
            // Questions about an attribute must not exclude the product missing that attribute.
            categories = [];
            excluded = [];
            Features = [];
            return;
        }

        var words = ReadNumbers(raw);
        DiscountsOnly = Regex.IsMatch(Text, @"\b(discounts?|discounted|deals?|sale|offers)\b");
        Cheapest = Regex.IsMatch(Text, @"\bcheapest\b");
        words = " " + Clean(words) + " ";

        // Longest name first, so "Nova H7 Wireless" doesn't also select "Nova H7".
        var names = catalog.SelectMany(p => new[] { p.Product.Name, p.Product.Sku }
            .Select(alias => (p.Product.Id, Alias: " " + Clean(alias) + " ")));
        // A short model name is safe only when it identifies a single product.
        var prefixes = catalog.Select(p => (p.Product.Id, Alias: " " +
                string.Join(' ', Clean(p.Product.Name).Split(' ').Take(2)) + " "))
            .Where(x => x.Alias.Any(char.IsDigit))
            .GroupBy(x => x.Alias).Where(group => group.Count() == 1).Select(group => group.First());
        var matches = new List<(int Position, int Id)>();
        foreach (var name in names.Concat(prefixes).OrderByDescending(x => x.Alias.Length))
        {
            int index = words.IndexOf(name.Alias, StringComparison.Ordinal);
            if (index < 0 || name.Alias.Length <= 2) continue;
            matches.Add((index, name.Id));
            words = words.Remove(index, name.Alias.Length).Insert(index, new string(' ', name.Alias.Length));
        }
        NamedIds = matches.OrderBy(x => x.Position).Select(x => x.Id).Distinct().ToList();
        Lookup = NamedIds.Count == 1 &&
            !Regex.IsMatch(Text, @"\b(recommend|suggest|buy|find|show|looking)\b");

        var categoryNames = catalog.Select(Category).ToHashSet();
        var terms = words.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Purpose = ShoppingPurpose.From(terms);
        excluded = Regex.Matches(words, @"\b(?:without|not|no|except|non)\s+(\w+)")
            .Select(m => m.Groups[1].Value).ToArray();
        categories = terms.Where(w => categoryNames.Contains(w) && !excluded.Contains(w)).Distinct().ToArray();
        // Read the scope before removing budget phrases such as "within a total budget of".
        var perItem = Regex.IsMatch(Text, @"\b(each|per (item|product|accessories)|individually|separately|individual|separate|alternatives)\b");
        Bundle = !perItem && (Regex.IsMatch(words,
            @"\b(bundle|combo|combination|package|together|both|(?:complete|full|whole) (?:\w+ )?setup)\b")
            || (categories.Length != 1 && NamedIds.Count != 1 && Regex.IsMatch(Text, @"\b(combined|overall|total)\b"))
            || (categories.Length >= 2 && !terms.Contains("or") && terms.Any(w => w is "and" or "plus")));
        if (Bundle) Lookup = false;
        // Negative terms need validation too. Unknown text must not bypass catalog matching.
        if (excluded.Any(word => !categoryNames.Contains(word) && !catalog.Any(p => Facts(p).Split(' ').Contains(word))))
            throw new AssistantException(400, "Please name a listed feature to exclude.");
        Features = terms.Where(w => !Fillers.Contains(w) && !categoryNames.Contains(w)
            && w is not ("without" or "not" or "no" or "except" or "non" or "ils" or "nis" or "shekels" or "shekel")
            && !(w == "or" && categories.Length >= 2)
            && !excluded.Contains(w)).Distinct().ToArray();
    }

    private static (List<int> Ids, string Remainder) ComparisonNames(string text, List<PricedProduct> catalog)
    {
        // Whole names and SKUs take precedence over fragments. Never guess an ambiguous fragment.
        var names = catalog.Select(p => (p.Product.Id, Name: Clean(p.Product.Name), Sku: Clean(p.Product.Sku))).ToList();
        var tokens = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var matches = new List<(int Index, int Id)>();
        var max = names.Select(p => p.Name.Split(' ').Length).DefaultIfEmpty(0).Max();
        for (var length = Math.Min(max, tokens.Length); length >= 1; length--)
        {
            for (var i = 0; i + length <= tokens.Length; i++)
            {
                var part = string.Join(' ', tokens, i, length);
                if (part.Length == 0 || part.Contains("  ") || part != part.Trim()) continue;
                var exact = names.Where(p => p.Name == part || p.Sku == part).ToList();
                if (exact.Count == 0)
                {
                    if (length == 1 && (Fillers.Contains(part) || matches.Count >= 2)) continue;
                    var partial = names.Where(p => (" " + p.Name + " ").Contains(" " + part + " ")).ToList();
                    if (length == 1 && part.All(char.IsDigit))
                    {
                        // A number by itself is allowed only as shorthand for the same product family.
                        if (matches.Count != 1 || i == 0 || tokens[i - 1] is not ("and" or "or" or "vs" or "versus")
                            || (i + 1 < tokens.Length && tokens[i + 1] is "ils" or "nis" or "shekels")) continue;
                        var family = names.Single(p => p.Id == matches[0].Id).Name.Split(' ')[0];
                        partial = partial.Where(p => p.Name.Split(' ')[0] == family).ToList();
                    }
                    exact = partial;
                }
                if (exact.Count != 1) continue;
                matches.Add((i, exact[0].Id));
                Array.Fill(tokens, "", i, length);
            }
        }
        var ids = matches.OrderBy(m => m.Index).Select(m => m.Id).Distinct().ToList();
        return (ids, string.Join(' ', tokens.Where(t => t.Length > 0)));
    }

    private string ReadNumbers(string input)
    {
        input = Regex.Replace(input, @"\b(under|below|less than|up to|at most|within) (?:a )?(?:total |combined )?budget of ", "$1 ");
        // Recognize numeric technical requirements before interpreting budgets.
        input = Regex.Replace(input, @"\b(at least|at most|over|above|under|below|more than|less than|minimum|maximum)\s+(\d+(?:\.\d+)?)\s+(hz|inch|inches|dpi|g|mm|ghz|kg|gb|w|h|khz|bit)\b", m =>
        {
            var bound = Bound(m.Groups[1].Value, m.Groups[2].Value);
            var unit = Clean(m.Groups[3].Value);
            measurements.Add(facts => Regex.Matches(facts, @"\b(\d+(?:\.\d+)?) " + unit + @"\b")
                .Any(value => decimal.TryParse(value.Groups[1].Value, CultureInfo.InvariantCulture, out var n) && bound(n)));
            return " ";
        });
        input = Regex.Replace(input, $@"\b(?:between |from )?{Amount}\s*{Money}?\s*(?:to\b|and\b|[-–])\s*{Amount}\s*{Money}?", m =>
        {
            prices.Add(Bound("at least", m.Groups[1].Value));
            prices.Add(Bound("at most", m.Groups[2].Value));
            return " ";
        });
        input = Regex.Replace(input, $@"\b(less than|more than|at most|at least|up to|under|below|above|over|from|within|max(?:imum)?|min(?:imum)?|budget(?: of| is)?)\s*{Amount}\s*{Money}?", m =>
        {
            prices.Add(Bound(m.Groups[1].Value, m.Groups[2].Value));
            return " ";
        });
        return Regex.Replace(input, $@"(?:{Money}\s*(\d+(?:\.\d+)?)|(\d+(?:\.\d+)?)\s*{Money})(?:\s+(or less|or more|max))?", m =>
        {
            prices.Add(Bound(m.Groups[3].Value, m.Groups[1].Value + m.Groups[2].Value));
            return " ";
        });
    }

    private static Func<decimal, bool> Bound(string comparison, string value)
    {
        if (!decimal.TryParse(value, CultureInfo.InvariantCulture, out var n))
            throw new AssistantException(400, "Please check the numbers in your question.");
        return comparison switch
        {
            "under" or "below" or "less than" => x => x < n,
            "above" or "over" or "more than" => x => x > n,
            "at least" or "minimum" or "min" or "from" or "or more" => x => x >= n,
            _ => x => x <= n
        };
    }

    private static string Clean(string value)
    {
        value = value.ToLowerInvariant().Replace("usb-c", "usbc").Replace("usb c", "usbc")
            .Replace("full hd", "fhd").Replace("quad hd", "qhd").Replace("display port", "displayport")
            .Replace("noise cancelling", "noise cancellation").Replace("refresh rate", "hz")
            .Replace("battery life", "battery").Replace("how heavy", "weight")
            .Replace("how big", "size").Replace("how fast", "hz").Replace("screen size", "inch")
            .Replace("what's", "what is").Replace("i'm", "i am").Replace("i'd", "i would").Replace("'s", "");
        value = Regex.Replace(value, @"(?<!\d)\.|\.(?!\d)", " ");
        value = Regex.Replace(value, @"[^a-z0-9.]+", " ").Trim();
        return string.Join(' ', value.Split(' ').Select(word => word switch
        {
            "monitors" or "screen" or "screens" or "display" or "displays" => "monitor",
            "accessory" or "peripherals" or "peripheral" => "accessories",
            "setups" => "setup", "programmer" or "programmers" => "developer",
            "keyboards" => "keyboard", "mice" => "mouse", "chairs" => "chair",
            "headsets" or "headphones" => "headset", "speakers" => "speaker",
            "mic" or "mics" or "microphones" => "microphone", "inches" => "inch",
            "hours" => "h", "grams" => "g", "hertz" => "hz", "grey" => "gray",
            "1440p" => "qhd", "1080p" => "fhd", "anc" => "cancellation",
            "switch" => "switches", "bt" => "bluetooth",
            _ => word
        }));
    }

    private static string Facts(PricedProduct row) =>
        Clean($"{row.Product.Name} {row.Product.Sku} {row.Product.Specifications} {row.Product.Description}");

    private static string Category(PricedProduct row) => Clean(row.Product.Category.Name);

    public bool FitsBudget(decimal price) => prices.All(test => test(price));

    public bool CompleteBundle(IReadOnlyList<PricedProduct> items)
    {
        if (items.Count is < 2 or > 3 || !FitsBudget(items.Sum(p => p.EffectivePrice))) return false;
        var kinds = items.Select(Category).ToHashSet();
        return kinds.Count == items.Count && categories.All(kinds.Contains)
            && NamedIds.All(id => items.Any(p => p.Product.Id == id));
    }

    public string? RequestedSpecification(string[] specifications)
    {
        return specifications.FirstOrDefault(spec =>
        {
            var words = Clean(spec);
            return words.Split(' ').Intersect(Features).Any()
                || (Features.Contains("resolution") && words.Contains(" x "))
                || (Features.Contains("size") && words.Contains("inch"))
                || (Features.Contains("weight") && Regex.IsMatch(words, @"\b(k?g)\b"));
        });
    }

    public bool Matches(PricedProduct row)
    {
        var product = row.Product;
        if (Compare) return NamedIds.Contains(product.Id) && FitsBudget(row.EffectivePrice);
        if (NamedIds.Count > 0 && !NamedIds.Contains(product.Id)) return false;
        if (!Compare && !Lookup && product.StockQuantity == 0) return false;
        if (DiscountsOnly && !row.ActivePercent.HasValue) return false;
        if (!Bundle && !FitsBudget(row.EffectivePrice)) return false;
        var category = Category(row);
        if (excluded.Contains(category)) return false;
        if (categories.Length > 0 && !categories.Contains(category)) return false;
        if (Broad && !Purpose!.Categories.Contains(category)) return false;

        var facts = Facts(row);
        var tokens = facts.Split(' ').ToHashSet();
        if (tokens.Contains("bluetooth")) tokens.Add("wireless");
        if (tokens.Contains("inch")) tokens.Add("size");
        if (tokens.Contains("g") || tokens.Contains("kg")) tokens.Add("weight");
        if (Regex.IsMatch(facts, @"\b\d+ x \d+\b")) tokens.Add("resolution");
        if (tokens.Contains("usbc")) tokens.Add("usb");
        return Features.All(tokens.Contains) && !excluded.Any(tokens.Contains) && measurements.All(test => test(facts));
    }
}
