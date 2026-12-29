using System.Text.RegularExpressions;

namespace SetupZone.Services;

// Only the last resolved search and up to three public product references are needed.
public record ChatContext(string Search, string[] Skus, decimal[] Prices)
{
    public static ChatContext Create(string search, ChatAnswer answer, Dictionary<int, string> skus) =>
        new(search.Length <= 400 && !answer.Quantity.HasValue ? search : "", answer.Products.Select(p => skus[p.Id]).ToArray(),
            answer.Products.Select(p => p.Price).ToArray());

    public string Resolve(string question)
    {
        var text = question.ToLowerInvariant().Trim(' ', '.', '?', '!');
        if (Skus.Length >= 2 && Regex.IsMatch(text, @"^(compare (them|both|these|those|the two|the first two)|which (one )?is better|what.s the difference)\b"))
            return $"compare {Skus[0]} vs {Skus[1]} " +
                Regex.Replace(text, @"^compare (them|both|these|those|the two|the first two)", "");
        if (Skus.Length > 0 && Regex.IsMatch(text, @"^(?:(?:is there|show me|find|something|anything|any|a|an) )*(cheaper|less expensive)(?: (?:one|ones|options?|alternatives?))?$"))
            return $"find {Search} under {Prices.Min().ToString(System.Globalization.CultureInfo.InvariantCulture)} ILS";
        const string referencePattern = @"\b(?:(?:the )?(first|second|third|last)(?: one| item| product)?|it|its|this one|that one)\b";
        if (Regex.IsMatch(text, referencePattern))
        {
            return Regex.Replace(text, referencePattern, reference =>
            {
                int index = reference.Groups[1].Value switch
                {
                    "second" => 1, "third" => 2, "last" => Skus.Length - 1, _ => 0
                };
                if (index < 0 || index >= Skus.Length)
                    throw new AssistantException(400, "Please specify the product name or SKU.");
                return Skus[index];
            });
        }
        if (Skus.Length == 1 && Regex.IsMatch(text, @"^(how much|price|in stock|available|specs|what about (the )?(weight|resolution|battery|refresh rate))$"))
            return $"{text} {Skus[0]}";
        var refinement = Regex.Replace(text, @"^(and |what about |how about |only |show me )+", "");
        refinement = Regex.Replace(refinement, @"\b(ones|options)\b", "").Trim();
        if (Search.Length > 0 && Regex.IsMatch(refinement, @"^(under|below|up to|at most|over|above|with|without|cheapest|wireless|bluetooth|on sale|discounted|cheaper|in stock)\b"))
        {
            var previous = Search;
            if (Regex.IsMatch(refinement, @"^(under|below|up to|at most|over|above)\s+\d+(?![\d.]*\s*(?:hz|inch|dpi))"))
                previous = Regex.Replace(previous, @"\b(under|below|up to|at most|within|budget of|over|above) *\d+(\.\d+)? *(ils|nis|shekels?)?\b", "", RegexOptions.IgnoreCase);
            return previous + " " + refinement;
        }
        return question;
    }
}
