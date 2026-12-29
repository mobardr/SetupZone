using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SetupZone.Data;
using SetupZone.Models;

namespace SetupZone.Services;

public class CancellationService(ShopDbContext db)
{
    public async Task<string?> CancelAsync(int orderId, string customerId, string? reason)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            // The conditional update claims the order before any stock can be returned.
            var now = DateTimeOffset.UtcNow;
            var claimed = await db.Orders.Where(o => o.Id == orderId && o.CustomerId == customerId
                    && o.PaymentSucceeded && (o.Status == OrderStatus.Pending || o.Status == OrderStatus.Processing))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(o => o.Status, OrderStatus.Cancelled)
                    .SetProperty(o => o.CancelledAt, now)
                    .SetProperty(o => o.CancellationReason, reason)
                    .SetProperty(o => o.RefundedAmount, o => o.Total));
            if (claimed == 0)
                return "This order cannot be cancelled. Only pending or processing orders can be cancelled.";

            // Use the same lock order as checkout. Hidden and removed products still own their stock.
            var lines = await db.OrderItems.Where(i => i.OrderId == orderId)
                .OrderBy(i => i.ProductId).Select(i => new { i.ProductId, i.Quantity }).ToListAsync();
            if (lines.Count == 0) return "The order has no items. Please contact the shop.";
            foreach (var line in lines)
            {
                var restored = await db.Products.IgnoreQueryFilters()
                    .Where(p => p.Id == line.ProductId && p.StockQuantity <= int.MaxValue - line.Quantity)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity + line.Quantity));
                // Leaving without Commit rolls back the refund, status and all earlier lines.
                if (restored != 1)
                    return "We couldn't restore all items to inventory. Your order is unchanged. Please contact the shop.";
            }

            await transaction.CommitAsync();
            return null;
        }
        catch (SqlException ex) when (ex.Number == 1205)
        {
            return "The shop is busy. Refresh your orders and try again.";
        }
    }
}
