using System.ComponentModel.DataAnnotations;
using SetupZone.Services;
using SetupZone.Models;

namespace SetupZone.ViewModels;

public class ReviewForm
{
    [Required, Range(1, 5)]
    public int? Rating { get; set; }
    [StringLength(1500)]
    public string? Comment { get; set; }
}

public record ReviewRow(int Id, int Rating, string? Comment, DateTimeOffset UpdatedAt, bool IsHidden, bool IsMine);
public record ProductCard(PricedProduct Offer, double? Average, int Count)
{
    // Keep both aggregates in the catalog query instead of loading reviews for every card.
    public static IQueryable<ProductCard> WithRatings(IQueryable<PricedProduct> products, IQueryable<ProductReview> published) =>
        products.Select(p => new ProductCard(p,
            published.Where(r => r.ProductId == p.Product.Id).Average(r => (double?)r.Rating),
            published.Count(r => r.ProductId == p.Product.Id)));
}
public record ProductDetails(PricedProduct Offer, List<ReviewRow> Reviews, bool Eligible)
{
    public Product Product => Offer.Product;
    public ReviewRow? Mine => Reviews.SingleOrDefault(r => r.IsMine);
    public List<ReviewRow> Published => Reviews.Where(r => !r.IsHidden).ToList();
}

public record ModerationRow(int Id, string ProductName, int Rating, string? Comment, DateTimeOffset UpdatedAt, bool IsHidden);
