using System.Net.Http.Headers;
using System.Text.Json.Serialization;

namespace SetupZone.Services;

internal static class GroqService
{
    private const string Endpoint = "https://api.groq.com/openai/v1/chat/completions";

    public static HttpRequestMessage CreateRequest(IConfiguration config, string instructions, string data)
    {
        var key = config["Groq:ApiKey"]?.Trim();
        var model = config["Groq:Model"];
        if (string.IsNullOrWhiteSpace(key) || key.Any(char.IsWhiteSpace) || string.IsNullOrWhiteSpace(model))
            throw RecommendationService.NotConfigured();

        var request = new HttpRequestMessage(HttpMethod.Post, Endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        request.Content = JsonContent.Create(new
        {
            model,
            messages = new[]
            {
                new { role = "system", content = instructions },
                new { role = "user", content = data }
            },
            reasoning_effort = "low",
            max_completion_tokens = 1024,
            response_format = new
            {
                type = "json_schema",
                json_schema = new
                {
                    name = "catalog_selection",
                    strict = true,
                    schema = new
                    {
                        type = "object",
                        properties = new { productIds = new { type = "array", items = new { type = "integer" } } },
                        required = new[] { "productIds" },
                        additionalProperties = false
                    }
                }
            }
        });
        return request;
    }

    public static async Task<string?> ReadAnswerAsync(HttpContent content, CancellationToken token)
    {
        var result = await content.ReadFromJsonAsync<GroqResponse>(token);
        var choice = result?.Choices?.FirstOrDefault();
        return choice?.FinishReason == "stop" ? choice.Message?.Content : null;
    }

    private record GroqResponse(Choice[]? Choices);
    private record Choice([property: JsonPropertyName("finish_reason")] string? FinishReason, Message? Message);
    private record Message(string? Content);
}
