using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SetupZone.Data;
using SetupZone.Models;
using SetupZone.Services;

namespace SetupZone.Controllers;

[Authorize(Roles = ShopRoles.Customer), RequireHttps]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ConversationsController(ShopDbContext db, ChatCart cart) : Controller
{
    private string Owner => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private IQueryable<Conversation> Mine => db.Conversations.Where(c => c.CustomerId == Owner);

    [HttpGet]
    public async Task<IActionResult> Index() => Json(await Mine.OrderByDescending(c => c.UpdatedAt)
        .Select(c => new { c.Id, c.Title }).ToListAsync());

    [HttpPost]
    public async Task<IActionResult> Create()
    {
        var conversation = new Conversation { CustomerId = Owner };
        db.Conversations.Add(conversation);
        await db.SaveChangesAsync();
        return Json(new { conversation.Id, conversation.Title });
    }

    [HttpPost]
    public async Task<IActionResult> Rename(int id, [FromForm] string? title)
    {
        title = title?.Trim();
        if (string.IsNullOrEmpty(title) || title.Length > 80)
            return BadRequest(new { message = "Enter a title of 1 to 80 characters." });
        var changed = await Mine.Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Title, title));
        return changed == 1 ? Ok() : NotFound();
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id) =>
        await Mine.Where(c => c.Id == id).ExecuteDeleteAsync() == 1 ? Ok() : NotFound();

    [HttpGet]
    public async Task<IActionResult> Messages(int id)
    {
        var conversation = await Mine.AsNoTracking().Include(c => c.Messages).SingleOrDefaultAsync(c => c.Id == id);
        if (conversation is null) return NotFound();
        var visible = await db.Products.Select(p => p.Id).ToHashSetAsync();
        return Json(conversation.Messages.OrderBy(m => m.Id).Select(m =>
        {
            var answer = ChatSession.ReadAnswer(m);
            if (answer.Products.Any(p => !visible.Contains(p.Id)))
                answer = new ChatAnswer("A product in this earlier reply is no longer listed.", []);
            return new { m.Question, m.SentAt, answer, messageId = m.Id, m.CartDecision };
        }));
    }

    [HttpPost]
    public async Task<IActionResult> Decide([FromRoute] int id, [FromForm] string? decision)
    {
        if (decision is not ("Confirm" or "Cancel")) return BadRequest();
        try { return Ok(await cart.DecideAsync(Owner, id, decision == "Confirm")); }
        catch (AssistantException error) { return StatusCode(error.Status, new { message = error.Message }); }
    }
}
