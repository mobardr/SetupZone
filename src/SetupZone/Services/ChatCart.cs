using System.Data;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SetupZone.Data;

namespace SetupZone.Services;

public class ChatCart(ShopDbContext db, PricingService pricing, CartService carts)
{
    private const string Command = @"^(?:(?:please|can you|could you|i want to|i would like to)\s+)*(?:add|put|place)\s+";
    public static bool IsRequest(string text) => Regex.IsMatch(text, Command, RegexOptions.IgnoreCase);

    public async Task<ChatAnswer> ProposeAsync(string? owner, string text, CancellationToken token)
    {
        if (owner == null) throw new AssistantException(401, "Log in as a customer to add products.");
        var subject = Regex.Replace(text.ToLowerInvariant(), Command, "");
        subject = Regex.Replace(subject, @"\s+(?:(?:in|into|to)\s+)?(?:my |the )?(?:shopping )?(?:cart|basket)\b|[?!.]+$|\bplease\b", " ").Trim();
        var amount = Regex.Match(subject, @"^(?<n>[+-]?\d+(?:\.\d+)?|one|two|three|four|five|six|seven|eight|nine|ten)(?:\s*x)?\s+(?:(?:units?|pieces?|copies)\s+)?(?:of\s+)?|\s+(?:x|quantity|qty)\s*(?<n>[+-]?\d+)$");
        var number = amount.Groups["n"].Value;
        string[] numbers = ["zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten"];
        var quantity = amount.Success ? Array.IndexOf(numbers, number) : 1;
        if ((quantity < 0 && !int.TryParse(number, out quantity)) || quantity < 1)
            throw new AssistantException(400, "Choose a positive whole quantity.");
        if (amount.Success) subject = subject.Remove(amount.Index, amount.Length).Trim();

        var publicOffers = await pricing.WithPrices(db.Products.AsNoTracking().Include(p => p.Category)).ToListAsync(token);
        var query = new CatalogQuestion(subject, publicOffers);
        var matches = publicOffers.Where(query.Matches).ToList();
        if (query.Compare || query.Bundle || matches.Count != 1 || string.IsNullOrWhiteSpace(subject))
            throw new AssistantException(400, "Please specify one available product by name or SKU.");
        var offer = matches.Single();
        var product = offer.Product;
        var existing = await db.CartItems.Where(i => i.Cart.CustomerId == owner && i.ProductId == product.Id)
            .Select(i => i.Quantity).SingleOrDefaultAsync(token);
        if (quantity + (long)existing > product.StockQuantity)
            throw new AssistantException(409, "Not enough stock for this quantity, including items in your cart.");
        return new ChatAnswer("Review this addition before confirming.", [ShoppingAssistant.Card(offer, query)],
            Quantity: quantity, Total: quantity * offer.EffectivePrice);
    }

    public async Task<object> DecideAsync(string owner, int messageId, bool confirm)
    {
        // Claim this pending message once. The decision and the cart write commit together.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        var mine = db.ChatMessages.Where(m => m.Id == messageId && m.Conversation.CustomerId == owner);
        var changed = await mine.Where(m => m.CartDecision == "Pending")
            .ExecuteUpdateAsync(set => set.SetProperty(m => m.CartDecision, confirm ? "Confirmed" : "Cancelled"));
        var message = await mine.AsNoTracking().SingleOrDefaultAsync();
        if (message?.CartDecision == null) throw new AssistantException(404, "Proposal not found.");
        string? error = null;
        if (changed == 1 && confirm)
        {
            var answer = ChatSession.ReadAnswer(message);
            var item = answer.Products.Single();
            var offer = await pricing.WithPrices(db.Products.AsNoTracking(), DateTimeOffset.UtcNow)
                .SingleOrDefaultAsync(p => p.Product.Id == item.Id);
            if (offer == null || offer.Product.Name != item.Name || offer.EffectivePrice != item.Price ||
                offer.Product.Price != (item.OriginalPrice ?? item.Price))
                error = "The product or price changed. Ask for a new proposal.";
            else
                error = await carts.ChangeAsync(owner, item.Id, answer.Quantity!.Value, add: true);
            if (error != null)
                await mine.ExecuteUpdateAsync(set => set.SetProperty(m => m.CartDecision, "Expired"));
        }
        await transaction.CommitAsync();
        var state = error == null ? message.CartDecision : "Expired";
        if (error != null) error = ChatReplies.Error(ChatSession.ReadAnswer(message).Language, 409, error);
        return new { state, count = await carts.CountAsync(owner), error };
    }
}
