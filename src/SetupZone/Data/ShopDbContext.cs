using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SetupZone.Models;

namespace SetupZone.Data;

public class ShopDbContext(DbContextOptions<ShopDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<ProductReview> ProductReviews => Set<ProductReview>();

    // A cancellation reverses the sale, but the original payment still happened.
    public IQueryable<Order> Sales => Orders.Where(o => o.PaymentSucceeded && o.Status != OrderStatus.Cancelled);
    public IQueryable<OrderItem> SoldItems => OrderItems.Where(i => i.Order.PaymentSucceeded && i.Order.Status != OrderStatus.Cancelled);
    public IQueryable<ProductReview> PublishedReviews => ProductReviews.Where(r => !r.IsHidden);

    public Task<bool> HasReceivedAsync(string customerId, int productId) =>
        SoldItems.AnyAsync(i => i.Order.CustomerId == customerId && i.ProductId == productId
            && i.Order.Status == OrderStatus.Delivered);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Conversation>().HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(c => c.CustomerId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Conversation>().HasIndex(c => new { c.CustomerId, c.UpdatedAt });
        modelBuilder.Entity<ChatMessage>().HasIndex(m => new { m.ConversationId, m.Id });
        modelBuilder.Entity<ApplicationUser>().HasIndex(u => u.NormalizedEmail).IsUnique();
        // Preserve the legacy column and its values without exposing it to account logic.
        modelBuilder.Entity<ApplicationUser>().Property<bool>("RequiresEmailConfirmation");

        modelBuilder.Entity<Category>().HasIndex(c => c.Name).IsUnique();

        var review = modelBuilder.Entity<ProductReview>();
        review.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.CustomerId).OnDelete(DeleteBehavior.Restrict);
        review.HasOne<Product>().WithMany().HasForeignKey(r => r.ProductId).OnDelete(DeleteBehavior.Restrict);
        review.HasIndex(r => new { r.ProductId, r.CustomerId }).IsUnique();
        review.Property(r => r.Comment).HasMaxLength(1500);
        review.ToTable(table => table.HasCheckConstraint("CK_ProductReviews_Rating", "[Rating] BETWEEN 1 AND 5"));

        modelBuilder.Entity<Cart>().HasOne<ApplicationUser>().WithOne()
            .HasForeignKey<Cart>(c => c.CustomerId);

        var item = modelBuilder.Entity<CartItem>();
        item.HasKey(i => new { i.CartId, i.ProductId });
        item.HasOne<Product>().WithMany().HasForeignKey(i => i.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
        item.ToTable(table => table.HasCheckConstraint("CK_CartItems_Quantity", "[Quantity] > 0"));

        var order = modelBuilder.Entity<Order>();
        order.HasIndex(o => o.CheckoutId).IsUnique();
        order.HasOne<ApplicationUser>().WithMany().HasForeignKey(o => o.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
        order.Property(o => o.Status).HasConversion<string>().HasMaxLength(16);
        order.Property(o => o.CancellationReason).HasMaxLength(500);
        order.ToTable(table =>
        {
            table.HasCheckConstraint("CK_Orders_Status", "[Status] IN ('Pending','Processing','Shipped','Delivered','Cancelled')");
            table.HasCheckConstraint("CK_Orders_Cancellation", """
                ([Status] = 'Cancelled' AND [CancelledAt] IS NOT NULL AND [PaymentSucceeded] = 1
                    AND [RefundedAmount] IS NOT NULL AND [RefundedAmount] = [Total])
                OR ([Status] <> 'Cancelled' AND [CancelledAt] IS NULL
                    AND [CancellationReason] IS NULL AND [RefundedAmount] IS NULL)
                """);
            table.HasCheckConstraint("CK_Orders_Total", "[Total] >= 0 AND [Total] <= [Subtotal]");
        });

        var line = modelBuilder.Entity<OrderItem>();
        line.HasKey(i => new { i.OrderId, i.ProductId });
        line.HasOne<Product>().WithMany().HasForeignKey(i => i.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
        line.ToTable(table => table.HasCheckConstraint("CK_OrderItems_Amounts", """
            [Quantity] > 0 AND [OriginalUnitPrice] > 0 AND [UnitPrice] BETWEEN 0 AND [OriginalUnitPrice]
            AND [LineTotal] = [UnitPrice] * [Quantity]
            AND ([DiscountPercent] IS NULL OR ([DiscountPercent] > 0 AND [DiscountPercent] < 100))
            """));

        var product = modelBuilder.Entity<Product>();
        product.HasIndex(p => p.Sku).IsUnique();
        product.HasQueryFilter(p => p.IsVisible && !p.IsDeleted);
        product.HasOne(p => p.Category)
            .WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        product.ToTable(table =>
        {
            table.HasCheckConstraint("CK_Products_Price", "[Price] > 0");
            table.HasCheckConstraint("CK_Products_Stock", "[StockQuantity] >= 0");
            table.HasCheckConstraint("CK_Products_ImageTile", "[ImageTile] BETWEEN 0 AND 5");
            table.HasCheckConstraint("CK_Products_Discount", """
                ([DiscountPercent] IS NULL AND [DiscountStart] IS NULL AND [DiscountEnd] IS NULL)
                OR ([DiscountPercent] IS NOT NULL AND [DiscountStart] IS NOT NULL AND [DiscountEnd] IS NOT NULL
                    AND [DiscountPercent] > 0 AND [DiscountPercent] < 100
                    AND [DiscountEnd] > [DiscountStart] AND [DiscountEnd] <= DATEADD(day, 7, [DiscountStart]))
                """);
        });
    }
}
