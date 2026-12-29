#:property PublishAot=false
#:project ../src/SetupZone/SetupZone.csproj
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using SetupZone.Data;
using SetupZone.Services;

// Run from the repository root. This file is outside the web app. No key or network API is used.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
builder.Configuration["AI:Provider"] = "Groq";
builder.Configuration["Groq:Model"] = "openai/gpt-oss-20b";
builder.Configuration["Groq:ApiKey"] = Guid.NewGuid().ToString("N");
builder.Configuration["Gemini:Model"] = "gemini-3.5-flash-lite";
builder.Configuration["Gemini:ApiKey"] = Guid.NewGuid().ToString("N");
var handler = new ControlledReply();
using var client = new HttpClient(handler);
var recommendations = new RecommendationService(client, builder.Configuration, builder.Environment);
var options = new DbContextOptionsBuilder<ShopDbContext>()
    .UseSqlServer(@"Server=localhost\SQLEXPRESS;Database=SetupZoneDb;Integrated Security=True;Encrypt=True;TrustServerCertificate=True").Options;
await using var db = new ShopDbContext(options);
var pricing = new PricingService();
var assistant = new ShoppingAssistant(db, pricing, recommendations);
var catalog = await pricing.WithPrices(db.Products.AsNoTracking().Include(p => p.Category)).ToListAsync();
var orbit = catalog.Single(p => p.Product.Sku == "OR27");
var price = orbit.EffectivePrice.ToString(CultureInfo.InvariantCulture);
var token = CancellationToken.None;

Check(orbit.Product.StockQuantity > 0 && orbit.EffectivePrice < 1000, "Sample OR27 is available below 1000 ILS");
var answer = await assistant.AskAsync("Find me a QHD gaming monitor under 1000 ILS.", token);
var card = answer.Products.Single(p => p.Id == orbit.Product.Id);
Check(card.Price == orbit.EffectivePrice && card.Stock == orbit.Product.StockQuantity, "Verified price and stock");
Check((await assistant.AskAsync($"Find OR27 under {price} ILS", token)).Products.Length == 0, "Exclusive budget");
Check((await assistant.AskAsync($"Find OR27 up to {price} ILS", token)).Products.Length == 1, "Inclusive budget");
Check((await assistant.AskAsync("Find a monitor in the 800-1000 ILS range", token)).Products
    .Any(p => p.Id == orbit.Product.Id), "Price range with a hyphen");
Check((await assistant.AskAsync("Find a monitor under 10 ILS", token)).Products.Length == 0, "No matches");
Check((await assistant.AskAsync("What is the weight of OR27?", token)).Message.Contains("unavailable"), "Missing specification");
Check((await assistant.AskAsync("Is the Orbit 27 QHD in stock?", token)).Products.Single().Stock > 0, "Stock lookup");

var comparison = await assistant.AskAsync("Compare Orbit 27 QHD and Orbit 24 FHD", token);
Check(comparison.Comparison && comparison.Products.Length == 2, "Comparison");
var gaming = await assistant.AskAsync("Compare Orbit 27 QHD and Orbit 24 FHD.\nWhich one is better for gaming and why?", token);
Check(gaming.Comparison && gaming.RecommendedId == orbit.Product.Id && gaming.Message.Contains("gaming")
    && gaming.Rows!.Any(r => r.Label == "Refresh rate" && r.Left != r.Right), "Gaming comparison and explanation");
foreach (var question in new[] { "Compare Orbit 27 and Orbit 24", "Compare 27 QHD vs 24 FHD", "Compare Orbit 27 and 24",
    "Which one is better, OR27 or OR24?", "Orbit 27 versus Orbit 24 for gaming" })
{
    var parsed = new CatalogQuestion(question, catalog);
    var result = await assistant.AskAsync(question, token);
    Check(!parsed.HasBudget && result.Comparison && result.Products.Select(p => p.Id)
        .SequenceEqual(gaming.Products.Select(p => p.Id)), $"Resolve models before budgets: {question}");
}
var missing = await assistant.AskAsync("Compare Orbit 27 and Orbit 24 on response time and HDR", token);
Check(missing.Comparison && missing.Rows!.Count(r => r.Left == "Not specified" && r.Right == "Not specified") >= 2,
    "Missing requested attributes do not discard the pair");
var pairOfHeadsets = await assistant.AskAsync("Compare Nova H7 with Nova H7 Wireless for gaming", token);
Check(pairOfHeadsets.Comparison && pairOfHeadsets.Rows!.Any(r => r.Label == "Battery life" &&
    r.Left == "Not specified" && r.Right.Contains("26 h")), "Longest name wins, battery missing on only one side");
Check((await assistant.AskAsync("Compare Prism K68 with Orbit 27", token)).Products.Length == 0,
    "Ambiguous fragment needs clarification");
Check((await assistant.AskAsync("Compare Orbit 27 and Orbit 24 under 10 ILS", token)).Products.Length == 0,
    "Explicit budget still enforced");
Check((await assistant.AskAsync("Compare K68 Tactile vs K68 Linear for programming", token)).Comparison,
    "Unique partial keyboard names");
Check((await assistant.AskAsync("Compare Glide Air vs Orbit 24 for office work", token)).Comparison,
    "Different categories remain comparable");
var results = (await assistant.AskAsync("Recommend a gaming keyboard", token)).Products;
Check(results.Length is > 0 and <= 3 && results.DistinctBy(p => p.Id).Count() == results.Length &&
    results.All(p => p.Stock > 0 && catalog.Any(row => row.Product.Id == p.Id && row.Product.Category.Name == "Keyboards")),
    "Only unique, available keyboards");

const string broad = "I have a budget of 500 ILS.\nWhat gaming accessories would you recommend?";
var broadAnswer = await assistant.AskAsync(broad, token);
var offered = catalog.Where(row => handler.LastCandidates.Contains(row.Product.Id)).ToList();
Check(handler.LastPurpose == "gaming" && handler.LastMode == "recommendation" &&
    offered.Select(p => p.Product.Category.Name).ToHashSet().SetEquals(["Keyboards", "Mice", "Headsets"]) &&
    offered.All(p => p.EffectivePrice <= 500 && p.Product.StockQuantity > 0 && p.Product.IsVisible && !p.Product.IsDeleted),
    "Gaming accessories use related categories, active price, stock and visibility");
Check(broadAnswer.Products.Length == 3 && broadAnswer.Products.All(p => p.Price <= 500) &&
    broadAnswer.Message.Contains("separate options"), "Individual options use the budget per item");
var total = await assistant.AskAsync("Gaming accessories within a total budget of 500 ILS", token);
Check(handler.LastMode == "bundle" && total.Products.Length is 2 or 3 && total.Products.Sum(p => p.Price) <= 500,
    "Keep total budget scope when removing price words");
var each = await assistant.AskAsync("Recommend a mouse and keyboard under 500 ILS each", token);
Check(handler.LastMode == "recommendation" && each.Products.Length > 0 && each.Products.All(p => p.Price < 500),
    "Each means separate options even with multiple categories");
foreach (var phrase in new[] { "gaming setup", "office equipment", "programming accessories" })
{
    var picks = await assistant.AskAsync($"Recommend {phrase} under 500 ILS", token);
    Check(picks.Products.Length is > 0 and <= 3 && picks.Products.All(p => p.Price < 500 && p.Stock > 0),
        $"Broad intent: {phrase}");
    var purpose = new CatalogQuestion(phrase, catalog).Purpose!;
    var scores = handler.LastCandidates.Select(id => purpose.Relevance(catalog.Single(row => row.Product.Id == id))).ToList();
    Check(scores.SequenceEqual(scores.OrderDescending()), $"Use stored product facts to rank candidates for {phrase}");
}
var wireless = await assistant.AskAsync("Recommend gaming accessories with Bluetooth under 500 ILS", token);
Check(wireless.Products.Length > 0 && wireless.Products.All(p =>
    p.Specifications.Any(s => s.Contains("Bluetooth"))), "Explicit features still required");
var beforeEmpty = handler.RequestCount;
Check((await assistant.AskAsync("Find gaming accessories under 10 ILS", token)).Products.Length == 0 &&
    (await assistant.AskAsync("Find gaming accessories with holographic keys", token)).Products.Length == 0 &&
    handler.RequestCount == beforeEmpty, "No invented matches and no provider call on impossible requests");
var pair = await assistant.AskAsync("Recommend a gaming keyboard and mouse together under 500 ILS", token);
Check(handler.LastMode == "bundle" && pair.Products.Length == 2 && pair.Products.Sum(p => p.Price) < 500 &&
    pair.Message.Contains("in total"), "A combined budget applies to the complete pair");
var pairTotal = pair.Products.Sum(p => p.Price).ToString("0.00", CultureInfo.InvariantCulture);
Check((await assistant.AskAsync($"Keyboard and mouse bundle under {pairTotal} ILS", token)).Products.Length == 0 &&
    (await assistant.AskAsync($"Keyboard and mouse bundle up to {pairTotal} ILS", token)).Products.Length == 2,
    "Strict and inclusive total budgets");
Check((await assistant.AskAsync("Keyboard, mouse and headset bundle under 500 ILS", token)).Products.Length == 0,
    "Do not substitute a pair for a requested triple");
handler.PartialBundle = true;
Check((await assistant.AskAsync("Keyboard and mouse together under 500 ILS", token)).Products.Length == 0,
    "Reject incomplete AI bundle");
handler.PartialBundle = false;
handler.InvalidIdsOnly = true;
var rejected = await assistant.AskAsync("Find a gaming monitor under 1000 ILS", token);
Check(rejected.Products.Length == 0 && rejected.Message.Contains("couldn't find"),
    "No invented cards when all IDs are invalid");
handler.InvalidIdsOnly = false;
handler.Status = HttpStatusCode.GatewayTimeout;
await ExpectError(504);
handler.NetworkFailure = true;
await ExpectError(503);
handler.NetworkFailure = false;
var calls = handler.RequestCount;
handler.Status = HttpStatusCode.TooManyRequests;
await ExpectError(429);
handler.Status = HttpStatusCode.Forbidden;
await ExpectError(503);
handler.Status = HttpStatusCode.OK;
handler.Truncated = true;
await ExpectError(502);
handler.Truncated = false;
builder.Configuration["Groq:ApiKey"] = "";
await ExpectError(503);
builder.Configuration["AI:Provider"] = "Unknown";
await ExpectError(503);
Check(handler.RequestCount == calls + 3, "No retries or fallback on missing keys, invalid providers or API errors");

builder.Configuration["AI:Provider"] = "Groq";
builder.Configuration["Groq:ApiKey"] = Guid.NewGuid().ToString("N");
foreach (var (text, language) in new[]
{
    ("أريد شاشة ألعاب QHD بأقل من ١٠٠٠ شيكل", "ar"),
    ("המלץ לי על מסך גיימינג QHD מתחת ל-1000 ש״ח", "he")
})
{
    var normalized = ChatLanguage.Normalize(text);
    var localized = ChatReplies.Localize(await assistant.AskAsync(normalized, token), ChatLanguage.Detect(text));
    Check(localized.Language == language && localized.Products.Any(p => p.Id == orbit.Product.Id)
        && localized.Products.All(p => p.Price < 1000 && p.Stock > 0), $"Localized recommendation {language}");
}
foreach (var text in new[] { "قارن بين Orbit 27 و Orbit 24 للألعاب", "השווה בין Orbit 27 ו Orbit 24 לגיימינג" })
{
    var result = await assistant.AskAsync(ChatLanguage.Normalize(text), token);
    Check(result.Comparison && result.Products.Length == 2, "Multilingual comparison");
}
var context = new ChatContext("find monitors under 1000 ILS", ["OR27", "OR24"], [899, 569]);
var arabicComparison = await assistant.AskAsync(
    ChatLanguage.Normalize("قارن بين Orbit 27 و Orbit 24 من حيث زمن الاستجابة و HDR"), token);
Check(arabicComparison.Rows!.Any(r => r.Label == "Response time" && r.Left == "Not specified"),
    "Arabic comparison with missing response time");
Check(context.Resolve("Compare the first and the second").Contains("OR27 and OR24"), "Two references");
Check(context.Resolve("Only under 600 ILS").Contains("600") && !context.Resolve("Only under 600 ILS").Contains("1000"),
    "Replace the budget in a refinement");
Check(context.Resolve(ChatLanguage.Normalize("كم سعره؟")).Contains("OR27"), "Arabic follow-up");
Check(context.Resolve(ChatLanguage.Normalize("כמה הוא עולה?")).Contains("OR27"), "Hebrew follow-up");
Check(ChatCart.IsRequest(ChatLanguage.Normalize("أضف قطعتين منه إلى السلة")) &&
    ChatCart.IsRequest(ChatLanguage.Normalize("הוסף 2 ממנו לסל")), "Multilingual cart intent");
await assistant.AskAsync("Recommend gaming accessories under 500 ILS", token);
Check(!handler.LastPayload.Contains("Recommend gaming accessories") && !handler.LastPayload.Contains("customerId"),
    "Provider sees a catalog request without a raw transcript or owner field");

builder.Configuration["AI:Provider"] = "Gemini";
handler.ExpectGemini = true;
var alternate = await assistant.AskAsync("Compare Orbit 27 QHD and Orbit 24 FHD", token);
Check(alternate.Comparison && alternate.Products.Length == 2, "Optional Gemini comparison");
Check(!db.ChangeTracker.HasChanges(), "No pending changes");

async Task ExpectError(int expectedStatus)
{
    try
    {
        await assistant.AskAsync("Is OR27 in stock?", token);
        throw new InvalidOperationException("Expected an assistant error");
    }
    catch (AssistantException error)
    {
        Check(error.Status == expectedStatus, $"Handled HTTP {expectedStatus}");
    }
}

static void Check(bool ok, string name)
{
    if (!ok) throw new InvalidOperationException(name);
    Console.WriteLine("PASS " + name);
}

class ControlledReply : HttpMessageHandler
{
    public bool ExpectGemini { get; set; }
    public bool Truncated { get; set; }
    public int RequestCount { get; private set; }
    public string LastPayload { get; private set; } = "";
    public bool PartialBundle { get; set; }
    public bool InvalidIdsOnly { get; set; }
    public bool NetworkFailure { get; set; }
    public string? LastMode { get; private set; }
    public string? LastPurpose { get; private set; }
    public List<int> LastCandidates { get; private set; } = [];
    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        RequestCount++;
        if (NetworkFailure) throw new HttpRequestException();
        using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
        var root = body.RootElement;
        JsonElement data;
        if (ExpectGemini)
        {
            if (request.RequestUri?.AbsoluteUri != "https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash-lite:generateContent"
                || request.Headers.Authorization != null || !request.Headers.Contains("x-goog-api-key"))
                throw new InvalidOperationException("Invalid Gemini request");
            data = root.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text");
        }
        else
        {
            var format = root.GetProperty("response_format");
            var schema = format.GetProperty("json_schema");
            if (request.Method != HttpMethod.Post || request.RequestUri?.AbsoluteUri != "https://api.groq.com/openai/v1/chat/completions"
                || request.Headers.Authorization?.Scheme != "Bearer" || request.Headers.Contains("x-goog-api-key")
                || root.GetProperty("model").GetString() != "openai/gpt-oss-20b"
                || format.GetProperty("type").GetString() != "json_schema" || !schema.GetProperty("strict").GetBoolean()
                || schema.GetProperty("schema").GetProperty("additionalProperties").GetBoolean())
                throw new InvalidOperationException("Invalid Groq request");
            data = root.GetProperty("messages")[1].GetProperty("content");
        }
        if (Status != HttpStatusCode.OK) return new HttpResponseMessage(Status);
        using var payload = JsonDocument.Parse(data.GetString()!);
        LastPayload = data.GetString()!;
        var ids = payload.RootElement.GetProperty("products").EnumerateArray()
            .Select(p => p.GetProperty("id").GetInt32()).ToList();
        LastMode = payload.RootElement.GetProperty("mode").GetString();
        LastPurpose = payload.RootElement.GetProperty("purpose").GetString();
        LastCandidates = ids;
        // Deliberately supply untrusted fields, an unknown ID, a duplicate and too many results.
        var text = JsonSerializer.Serialize(new { productIds = new[] { -1, ids[0] }.Concat(ids), price = -1, stock = -1 });
        if (InvalidIdsOnly) text = """{"productIds":[-1,"invalid",null],"price":0,"stock":999}""";
        if (LastMode == "bundle")
        {
            var selection = payload.RootElement.GetProperty("bundleOptions")[0].EnumerateArray().Select(p => p.GetInt32());
            text = JsonSerializer.Serialize(new { productIds = PartialBundle ? selection.Take(1) : selection });
        }
        if (!ExpectGemini)
        {
            var choice = new { finish_reason = Truncated ? "length" : "stop", message = new { content = text } };
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { choices = new[] { choice } })
            };
        }
        var candidate = new { finishReason = "STOP", content = new { parts = new[] { new { text } } } };
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { candidates = new[] { candidate } })
        };
    }
}
