using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SetupZone.Data;
using SetupZone.Models;
using SetupZone.ViewModels;

namespace SetupZone.Services;

public record ReviewedItem(int ProductId, int Quantity, decimal Price, decimal UnitPrice, decimal? Discount);
public record CheckoutReview(Guid CheckoutId, string CustomerId, bool IsBuyNow, List<ReviewedItem> Lines);
public enum PaymentResult { Paid, Declined, PriceChanged, Unavailable, CartChanged, Retry }
public record PaymentResponse(PaymentResult Result, int? OrderId = null);

public class CheckoutService(ShopDbContext db, PricingService pricing, IDataProtectionProvider protection)
{
    private readonly IDataProtector protector = protection.CreateProtector("SetupZone.Checkout.v1");

    public CheckoutReview CreateReview(CartViewModel cart, string customerId)
    {
        var lines = cart.Lines.Select(line => new ReviewedItem(line.ProductId, line.Quantity,
            line.Offer!.Product.Price, line.Offer.EffectivePrice, line.Offer.ActivePercent)).ToList();
        return new CheckoutReview(Guid.NewGuid(), customerId, cart.IsBuyNow, lines);
    }

    public PaymentForm Protect(CheckoutReview review) => new()
    {
        CheckoutId = review.CheckoutId,
        Review = protector.Protect(JsonSerializer.Serialize(review))
    };

    public CheckoutReview? ReadReview(PaymentForm form, string customerId)
    {
        try
        {
            var review = JsonSerializer.Deserialize<CheckoutReview>(protector.Unprotect(form.Review));
            return review?.CustomerId == customerId && review.CheckoutId == form.CheckoutId ? review : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private Task<int?> PaidOrderAsync(CheckoutReview review) =>
        db.Orders.Where(o => o.CustomerId == review.CustomerId && o.CheckoutId == review.CheckoutId
            && o.PaymentSucceeded).Select(o => (int?)o.Id).SingleOrDefaultAsync();

    public async Task<PaymentResponse> ConfirmAsync(CheckoutReview review, PaymentForm form)
    {
        // Check before touching the cart: an earlier submission may have already emptied it.
        var existing = await PaidOrderAsync(review);
        if (existing.HasValue) return new(PaymentResult.Paid, existing);

        PaymentResponse response;
        try
        {
            response = await ProcessAsync(review, form);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 or 1205 })
        {
            // Unique key conflict or SQL Server deadlock. Our transaction has rolled back.
            response = new(PaymentResult.Retry);
        }
        catch (SqlException ex) when (ex.Number == 1205)
        {
            response = new(PaymentResult.Retry);
        }
        if (response.Result == PaymentResult.Paid) return response;

        // A simultaneous payment can also win the last unit or remove the cart line first.
        existing = await PaidOrderAsync(review);
        return existing.HasValue ? new(PaymentResult.Paid, existing) : response;
    }

    private async Task<PaymentResponse> ProcessAsync(CheckoutReview review, PaymentForm form)
    {
        var simulateSuccess = form.Outcome == "Success";
        // Disposing an uncommitted transaction rolls back every earlier line on any early return.
        await using var transaction = await db.Database.BeginTransactionAsync();
        var lines = review.Lines.OrderBy(i => i.ProductId).ToList();
        if (simulateSuccess)
        {
            // Lock products in the same order. SQL checks visibility and stock in the update itself.
            foreach (var line in lines)
            {
                var changed = await db.Products
                    .Where(p => p.Id == line.ProductId && p.StockQuantity >= line.Quantity)
                    .ExecuteUpdateAsync(update => update.SetProperty(p => p.StockQuantity,
                        p => p.StockQuantity - line.Quantity));
                if (changed != 1) return new(PaymentResult.Unavailable);
            }

            // A duplicate may have waited on the same products. Undo its tentative changes.
            var completed = await PaidOrderAsync(review);
            if (completed.HasValue) return new(PaymentResult.Paid, completed);
        }

        // Reprice after any lock waits, while the successful updates still hold their write locks.
        var now = DateTimeOffset.UtcNow;
        var ids = lines.Select(i => i.ProductId).ToArray();
        var offers = await pricing.WithPrices(db.Products.AsNoTracking().Where(p => ids.Contains(p.Id)), now)
            .ToDictionaryAsync(p => p.Product.Id);
        var order = new Order
        {
            CheckoutId = review.CheckoutId, CustomerId = review.CustomerId, PurchasedAt = now,
            IsBuyNow = review.IsBuyNow, PaymentSucceeded = true
        };
        foreach (var line in lines)
        {
            if (!offers.TryGetValue(line.ProductId, out var offer) ||
                (!simulateSuccess && offer.Product.StockQuantity < line.Quantity))
                return new(PaymentResult.Unavailable);

            var product = offer.Product;
            if (line.Price != product.Price || line.UnitPrice != offer.EffectivePrice ||
                line.Discount != offer.ActivePercent)
                return new(PaymentResult.PriceChanged);

            order.Items.Add(new OrderItem
            {
                ProductId = product.Id, ProductName = product.Name,
                ImagePath = product.ImagePath, ImageTile = product.ImageTile, Quantity = line.Quantity,
                OriginalUnitPrice = product.Price, DiscountPercent = offer.ActivePercent,
                UnitPrice = offer.EffectivePrice, LineTotal = offer.EffectivePrice * line.Quantity
            });
        }
        if (!simulateSuccess) return new(PaymentResult.Declined);

        order.Subtotal = order.Items.Sum(i => i.OriginalUnitPrice * i.Quantity);
        order.Total = order.Items.Sum(i => i.LineTotal);
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        if (!review.IsBuyNow)
        {
            foreach (var line in lines)
            {
                var removed = await db.CartItems.Where(i => i.Cart.CustomerId == review.CustomerId &&
                    i.ProductId == line.ProductId && i.Quantity == line.Quantity).ExecuteDeleteAsync();
                if (removed != 1) return new(PaymentResult.CartChanged);
            }
        }
        await transaction.CommitAsync();
        return new(PaymentResult.Paid, order.Id);
    }
}
