using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using SetupZone.Data;
using SetupZone.Models;

namespace SetupZone.Services;

public class ChatSession(ShopDbContext db, ShoppingAssistant assistant, ChatCart cart, IDataProtectionProvider protection)
{
    private readonly IDataProtector guestContext = protection.CreateProtector("SetupZone.GuestChat.v1");

    public static ChatAnswer ReadAnswer(ChatMessage message) =>
        JsonSerializer.Deserialize<ChatAnswer>(message.AnswerJson)!;

    public async Task<ChatAnswer> AskAsync(string? owner, int? id, string? context, string question, CancellationToken token)
    {
        Conversation? conversation = null;
        string? previous = null;
        if (id.HasValue)
        {
            conversation = await db.Conversations.SingleOrDefaultAsync(c => c.Id == id && c.CustomerId == owner, token)
                ?? throw new AssistantException(404, "Conversation not found.");
            previous = await db.ChatMessages.Where(m => m.ConversationId == id)
                .OrderByDescending(m => m.Id).Select(m => m.ContextJson).FirstOrDefaultAsync(token);
        }
        else if (owner is null && !string.IsNullOrEmpty(context))
        {
            try { previous = guestContext.Unprotect(context); }
            catch (CryptographicException) { throw new AssistantException(400, "Please start a new question."); }
        }

        var last = previous == null ? null : JsonSerializer.Deserialize<ChatContext>(previous);
        var language = ChatLanguage.Detect(question);
        var normalized = ChatLanguage.Normalize(question);
        if (string.IsNullOrWhiteSpace(normalized))
            throw new AssistantException(400, "Please ask about a product.");
        var search = last?.Resolve(normalized) ?? normalized;
        var answer = ChatCart.IsRequest(search)
            ? await cart.ProposeAsync(owner, search, token)
            : await assistant.AskAsync(search, token, owner);
        answer = ChatReplies.Localize(answer, language);
        var ids = answer.Products.Select(p => p.Id).ToArray();
        var skus = await db.Products.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Sku, token);
        if (answer.Products.Any(p => skus.GetValueOrDefault(p.Id) != p.Sku))
            throw new AssistantException(409, "The catalog changed. Please ask again.");
        var state = JsonSerializer.Serialize(ChatContext.Create(search, answer, skus));
        if (owner is null) return answer with { Context = guestContext.Protect(state) };

        if (conversation == null)
        {
            conversation = new Conversation { CustomerId = owner, Title = question[..Math.Min(question.Length, 60)] };
            db.Conversations.Add(conversation);
        }
        conversation.UpdatedAt = DateTimeOffset.UtcNow;
        var message = new ChatMessage
        {
            Question = question, AnswerJson = JsonSerializer.Serialize(answer), ContextJson = state,
            CartDecision = answer.Quantity.HasValue ? "Pending" : null
        };
        conversation.Messages.Add(message);
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateConcurrencyException) { throw new AssistantException(404, "Conversation not found."); }
        return answer with { ConversationId = conversation.Id, MessageId = message.Id };
    }
}
