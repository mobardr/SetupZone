using System.Text.RegularExpressions;

namespace SetupZone.Services;

internal static class GeminiService
{
    public static HttpRequestMessage CreateRequest(IConfiguration config, string instructions, string data)
    {
        var key = config["Gemini:ApiKey"] ?? config["GEMINI_API_KEY"];
        var model = config["Gemini:Model"] ?? "";
        if (string.IsNullOrWhiteSpace(key) || !Regex.IsMatch(model, @"^gemini-[a-zA-Z0-9.-]{1,64}\z"))
            throw RecommendationService.NotConfigured();

        var request = new HttpRequestMessage(HttpMethod.Post, $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent");
        request.Headers.Add("x-goog-api-key", key.Trim());
        request.Content = JsonContent.Create(new
        {
            systemInstruction = new { parts = new[] { new { text = instructions } } },
            contents = new[] { new { role = "user", parts = new[] { new { text = data } } } },
            generationConfig = new
            {
                responseMimeType = "application/json",
                responseJsonSchema = new
                {
                    type = "object",
                    properties = new { productIds = new { type = "array", items = new { type = "integer" }, maxItems = 3 } },
                    required = new[] { "productIds" }
                }
            }
        });
        return request;
    }

    public static async Task<string?> ReadAnswerAsync(HttpContent content, CancellationToken token)
    {
        var result = await content.ReadFromJsonAsync<GeminiResponse>(token);
        var candidate = result?.Candidates?.FirstOrDefault();
        if (candidate?.FinishReason != "STOP") return null;
        return candidate.Content?.Parts?.LastOrDefault(p => p is { Thought: false })?.Text;
    }

    private record GeminiResponse(Candidate[]? Candidates);
    private record Candidate(string? FinishReason, Content? Content);
    private record Content(Part[]? Parts);
    private record Part(string? Text, bool Thought);
}
