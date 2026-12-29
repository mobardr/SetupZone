using SetupZone.Models;

namespace SetupZone.ViewModels;

public class AdminDashboardViewModel
{
    public int TotalProducts { get; init; }
    public int VisibleProducts { get; init; }
    public int HiddenProducts => TotalProducts - VisibleProducts;
    public int OutOfStock { get; init; }
    public int Categories { get; init; }
    public int Customers { get; init; }
    public int ActiveDiscounts { get; init; }
    public int OrderCount { get; init; }
    public int PendingOrders { get; init; }
    public decimal Sales { get; init; }
    public long UnitsSold { get; init; }
    public int CancelledOrders { get; init; }
    public decimal Refunded { get; init; }
    public DateTimeOffset? LatestCancellation { get; init; }
    public List<Product> RestockList { get; init; } = [];
}
