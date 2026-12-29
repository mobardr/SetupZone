namespace SetupZone.Services;

// Intent describes a use, not a required word in a product's name or specification.
public record ShoppingPurpose(string Name, string[] Categories, string[] Signals)
{
    public static ShoppingPurpose? ForComparison(string[] words)
    {
        if (words.Any(w => w is "streaming" or "recording" or "podcasting"))
            return new("recording", [], ["cardioid", "khz", "microphone"]);
        if (words.Any(w => w is "music" or "listening"))
            return new("music", [], ["noise cancellation", "battery", "bluetooth"]);
        if (words.Any(w => w is "calls" or "meetings"))
            return new("calls", [], ["microphone", "noise cancellation", "bluetooth"]);
        if (words.Any(w => w is "study" or "studying" or "school"))
            return new("studying", [], ["noise cancellation", "bluetooth", "layout", "adjustable"]);
        return From(words);
    }

    public static ShoppingPurpose? From(string[] words)
    {
        var accessories = words.Contains("accessories");
        if (words.Any(w => w is "gaming" or "games" or "game" or "gamer" or "gamers" or "esports"))
            return new("gaming",
                accessories ? ["mouse", "keyboard", "headset"] : ["mouse", "keyboard", "headset", "monitor", "chair"],
                ["dpi", "linear switches", "mechanical", " hz", "boom microphone", "rgb", "2.4 ghz", "games"]);

        if (words.Any(w => w is "programming" or "coding" or "developer" or "developers"))
            return new("programming",
                accessories ? ["keyboard", "mouse", "headset"] : ["keyboard", "mouse", "monitor", "chair", "headset"],
                ["tactile", "layout", "switches", "cancellation", "lumbar", "bluetooth", "code editor", "ultrawide", "study"]);

        if (words.Any(w => w is "office" or "work" or "working" or "productivity"))
            return new("office work",
                accessories ? ["keyboard", "mouse", "headset", "audio"] : ["keyboard", "mouse", "headset", "monitor", "chair", "audio"],
                ["microphone", "bluetooth", "number pad", "adjustable", "lumbar", "layout", "calls", "work", "study"]);

        if (accessories)
            return new("accessories", ["keyboard", "mouse", "headset", "audio"], []);

        return null;
    }

    // These are ranking hints only. A product does not have to contain any particular hint.
    public int Relevance(PricedProduct row)
    {
        var facts = $"{row.Product.Specifications} {row.Product.Description}";
        return Signals.Count(signal => facts.Contains(signal, StringComparison.OrdinalIgnoreCase));
    }

    public string? Highlight(string[] specifications)
    {
        foreach (var signal in Signals)
        {
            var fact = specifications.FirstOrDefault(spec => spec.Contains(signal, StringComparison.OrdinalIgnoreCase));
            if (fact != null) return fact;
        }
        return null;
    }
}
