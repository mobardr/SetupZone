using SetupZone.Services;

namespace SetupZone.ViewModels;

public record CartLine(int ProductId, int Quantity, PricedProduct? Offer)
{
    public string? Problem => Offer switch
    {
        null => "This product is no longer available. Remove it to continue.",
        { Product.StockQuantity: 0 } => "Out of Stock. Remove this item to continue.",
        _ when Quantity > Offer.Product.StockQuantity => $"Only {Offer.Product.StockQuantity} available. Reduce the quantity to continue.",
        _ => null
    };

    public decimal OriginalTotal => (Offer?.Product.Price ?? 0) * Quantity;
    public decimal LineTotal => (Offer?.EffectivePrice ?? 0) * Quantity;
}

public class CartViewModel
{
    public required List<CartLine> Lines { get; init; }
    public bool IsBuyNow { get; init; }
    public PaymentForm? Payment { get; set; }
    public bool CanCheckout => Lines.Count > 0 && Lines.All(line => line.Problem is null);

    // Invalid lines stay visible so customers can fix them, but are excluded from the estimate.
    private IEnumerable<CartLine> AvailableLines => Lines.Where(line => line.Problem is null);
    public long ItemCount => AvailableLines.Sum(line => (long)line.Quantity);
    public decimal Subtotal => AvailableLines.Sum(line => line.OriginalTotal);
    public decimal Total => AvailableLines.Sum(line => line.LineTotal);
    public decimal Savings => Subtotal - Total;
}
