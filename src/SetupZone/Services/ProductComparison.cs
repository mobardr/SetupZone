using System.Globalization;
using System.Text.RegularExpressions;

namespace SetupZone.Services;

public record ComparisonRow(string Label, string Left, string Right);

public static class ProductComparison
{
    private const string Missing = "Not specified";

    // The catalog stores comma-separated text. Label the original values without inferring
    // missing features or assuming that two products list their specs in the same order.
    private static readonly (string Label, string Pattern)[] Attributes =
    [
        ("Screen size", @"\binch(es)?\b"),
        ("Resolution", @"\b\d+\s*[x×]\s*\d+\b"),
        ("Polling rate", @"polling rate"),
        ("Refresh rate", @"\b\d+(\.\d+)?\s*hz\b"),
        ("Panel", @"\b(ips|tn|va|oled|mini-led)\b"),
        ("Aspect ratio", @"^\d+:\d+$"),
        ("Shape", @"\b(curved|flat)\b"),
        ("Ports", @"\b(displayport|hdmi|vga|dvi)\b"),
        ("Layout", @"layout"),
        ("Switches", @"switch(es)?\b"),
        ("Key type", @"mechanical|membrane"),
        ("Lighting", @"\brgb\b|backlit"),
        ("Controls", @"knob|dial"),
        ("Weight", @"\b\d+(\.\d+)?\s*(kg|g|grams?)\b"),
        ("Sensitivity", @"\bdpi\b"),
        ("Color", @"^(black|white|gr[ae]y|blue|red|silver)$"),
        ("Battery life", @"battery"),
        ("Drivers", @"drivers?"),
        ("Microphone", @"microphone"),
        ("Noise control", @"noise cancel"),
        ("Connection", @"bluetooth|wired|wireless|ghz|usb-c|input"),
        ("Armrests", @"armrest"),
        ("Lumbar support", @"lumbar"),
        ("Headrest", @"headrest"),
        ("Backrest", @"\bback\b"),
        ("Adjustment", @"adjustment"),
        ("Recording", @"khz|\d+-bit"),
        ("Pickup pattern", @"cardioid"),
        ("Power", @"power|\d+\s*w\b"),
        ("Response time", @"\d+\s*ms\b"),
        ("HDR", @"\bhdr"),
        ("Brightness", @"nits|cd/m"),
        ("Contrast ratio", @"contrast"),
        ("Viewing angle", @"viewing angle"),
        ("Latency", @"latency"),
        ("Input lag", @"input lag"),
        ("Warranty", @"warranty")
    ];

    private static Dictionary<string, string> ReadSpecs(ChatProduct product)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var spec in product.Specifications)
        {
            var pair = spec.Split(':', 2, StringSplitOptions.TrimEntries);
            var labeled = pair.Length == 2 && pair[0].Any(char.IsLetter);
            var label = labeled ? pair[0] : Attributes.FirstOrDefault(rule =>
                Regex.IsMatch(spec, rule.Pattern, RegexOptions.IgnoreCase)).Label ?? "Other";
            var value = labeled ? pair[1] : spec;
            if (value.Length == 0) continue;
            values[label] = values.TryGetValue(label, out var previous) ? $"{previous}, {value}" : value;
        }
        return values;
    }

    public static ChatAnswer Build(ChatProduct[] products, CatalogQuestion query, int preferredId)
    {
        var a = products[0];
        var b = products[1];
        var left = ReadSpecs(a);
        var right = ReadSpecs(b);
        var topic = query.ComparisonTopic;
        var requested = Attributes.Select(rule => rule.Label)
            .Where(label => topic.Contains(label, StringComparison.OrdinalIgnoreCase)).ToList();
        if (Regex.IsMatch(topic, @"\bhz\b")) requested.Add("Refresh rate");
        if (topic.Contains("dpi")) requested.Add("Sensitivity");
        if (topic.Contains("battery")) requested.Add("Battery life");
        var labels = requested.Concat(left.Keys).Concat(right.Keys).Distinct(StringComparer.OrdinalIgnoreCase);
        var rows = labels.Select(label => new ComparisonRow(label,
            left.GetValueOrDefault(label, Missing), right.GetValueOrDefault(label, Missing))).ToArray();

        var (low, high) = a.Price <= b.Price ? (a, b) : (b, a);
        var gap = (high.Price - low.Price).ToString("#,##0.##", CultureInfo.InvariantCulture);
        var price = low.Price == high.Price ? "Both cost the same." : $"{low.Name} costs ₪{gap} less than {high.Name}.";
        var use = query.Purpose?.Name;
        var pick = preferredId == a.Id ? a : b;
        string advice;

        if (a.Stock == 0 && b.Stock == 0)
            return new($"Both are currently out of stock. {price}", products, true, rows);
        if (a.Stock == 0 || b.Stock == 0)
        {
            pick = a.Stock == 0 ? b : a;
            advice = $"I'd choose {pick.Name} if you need it now. It's the only one in stock.";
        }
        else if (use == "gaming" && Hertz(left) is decimal hzA && Hertz(right) is decimal hzB && hzA != hzB)
        {
            pick = hzA > hzB ? a : b;
            var faster = hzA > hzB ? left : right;
            var slower = hzA > hzB ? right : left;
            advice = $"For gaming, I'd choose {pick.Name}. Its {faster["Refresh rate"]} refresh rate can show smoother motion than {slower["Refresh rate"]} when your PC delivers enough frames.";
        }
        else
        {
            var other = pick == a ? b : a;
            var distinct = pick.Specifications.Except(other.Specifications, StringComparer.OrdinalIgnoreCase).ToArray();
            var feature = query.Purpose?.Highlight(distinct) ?? distinct.FirstOrDefault();
            if (feature == null || use == null)
            {
                var diff = rows.FirstOrDefault(r => r.Left != r.Right && r.Left != Missing && r.Right != Missing);
                var summary = diff == null ? "" : $" {a.Name} lists {diff.Left}, while {b.Name} lists {diff.Right}.";
                return new(price + summary, products, true, rows);
            }
            advice = $"For {use}, I'd choose {pick.Name}. {Explain(feature, pick.Reason)}";
        }
        return new($"{advice} {price}", products, true, rows, pick.Id);
    }

    // Explain the use of a recorded feature without claiming unmeasured performance.
    private static string Explain(string feature, string description)
    {
        return feature.ToLowerInvariant() switch
        {
            var s when s.Contains("tactile switches") => "The tactile switches give you a small bump you can feel with each keypress.",
            var s when s.Contains("linear switches") => "The linear switches have a smooth press without a tactile bump, useful for repeated keystrokes.",
            var s when s.Contains("dpi") => $"The {feature} sensitivity is worth considering if you prefer smaller mouse movements.",
            var s when s.Contains("2.4 ghz") => $"The {feature} connection keeps a cable out of your way.",
            var s when s.Contains("microphone") => $"The {feature} is useful for voice chat and calls.",
            var s when s.Contains("bluetooth") => "Bluetooth lets you connect to a compatible device without a cable.",
            var s when s.Contains("noise cancellation") => "Noise cancellation can reduce distractions around you.",
            var s when s.Contains("adjustable headrest") => "The adjustable headrest lets you adapt it to your sitting position.",
            var s when s.Contains("lumbar") => $"The {feature} provides lower-back support while seated.",
            _ => description
        };
    }

    private static decimal? Hertz(Dictionary<string, string> specs)
    {
        var rate = specs.GetValueOrDefault("Refresh rate", "");
        var number = Regex.Match(rate, @"^(\d+(?:\.\d+)?)\s*hz$", RegexOptions.IgnoreCase);
        return number.Success && decimal.TryParse(number.Groups[1].Value, CultureInfo.InvariantCulture, out var hz)
            ? hz : null;
    }
}
