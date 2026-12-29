using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SetupZone.Services;
using SetupZone.Models;
using System.Security.Claims;

namespace SetupZone.Controllers;

[AllowAnonymous, RequireHttps, EnableRateLimiting("chat")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AssistantController(ChatSession session) : Controller
{
    public record ChatRequest(string? Question, int? ConversationId, string? Context);

    [HttpPost, RequestSizeLimit(4096)]
    public async Task<IActionResult> Ask([FromBody] ChatRequest? request, CancellationToken token)
    {
        var language = ChatLanguage.Detect(request?.Question ?? "");
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(request?.Question) || request.Question.Length > 400)
            return BadRequest(new { message = ChatReplies.Error(language, 400, "Please enter a shopping question of 1 to 400 characters.") });

        try
        {
            var owner = User.IsInRole(ShopRoles.Customer) ? User.FindFirstValue(ClaimTypes.NameIdentifier) : null;
            return Ok(await session.AskAsync(owner, request.ConversationId, request.Context, request.Question.Trim(), token));
        }
        catch (AssistantException error)
        {
            return StatusCode(error.Status, new { message = ChatReplies.Error(language, error.Status, error.Message) });
        }
        catch (Exception) when (!token.IsCancellationRequested)
        {
            // Never expose provider errors, request headers or database details.
            return StatusCode(503, new { message = ChatReplies.Error(language, 503, "I couldn't check the catalog. Please try again later.") });
        }
    }
}
