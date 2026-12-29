-- Read-only checks for a running, seeded SetupZone database. No account data is returned.
SET NOCOUNT ON;

SELECT DB_NAME() AS DatabaseName,
       COUNT(*) AS VisibleProducts,
       COUNT(DISTINCT CategoryId) AS VisibleCategories,
       SUM(CASE WHEN StockQuantity > 0 THEN 1 ELSE 0 END) AS InStock
FROM dbo.Products WHERE IsDeleted = 0 AND IsVisible = 1;

IF (SELECT COUNT(*) FROM dbo.Products WHERE IsDeleted = 0 AND IsVisible = 1) < 25
    THROW 51000, 'The gallery needs at least 25 public products for the assignment.', 1;
IF (SELECT COUNT(DISTINCT CategoryId) FROM dbo.Products WHERE IsDeleted = 0 AND IsVisible = 1) < 4
    THROW 51001, 'The gallery needs products from at least four categories.', 1;
IF EXISTS (SELECT 1 FROM dbo.Products WHERE StockQuantity < 0 OR Price <= 0)
    THROW 51002, 'Invalid stock or base price.', 1;
IF EXISTS (SELECT 1 FROM dbo.Products GROUP BY Sku HAVING COUNT(*) > 1)
    THROW 51003, 'Repeated SKU.', 1;
IF EXISTS (SELECT 1 FROM dbo.Carts GROUP BY CustomerId HAVING COUNT(*) > 1)
    OR EXISTS (SELECT 1 FROM dbo.CartItems GROUP BY CartId, ProductId HAVING COUNT(*) > 1)
    OR EXISTS (SELECT 1 FROM dbo.CartItems WHERE Quantity < 1)
    THROW 51004, 'Invalid cart ownership or line quantities.', 1;
IF EXISTS (SELECT 1 FROM dbo.Orders GROUP BY CheckoutId HAVING COUNT(*) > 1)
    THROW 51005, 'Repeated checkout.', 1;
IF EXISTS (
    SELECT 1 FROM dbo.Orders o LEFT JOIN dbo.OrderItems i ON i.OrderId = o.Id
    GROUP BY o.Id, o.Subtotal, o.Total
    HAVING COUNT(i.ProductId) = 0 OR o.Total <> SUM(i.LineTotal)
       OR o.Subtotal <> SUM(i.Quantity * i.OriginalUnitPrice)
)
    THROW 51006, 'Missing lines or mismatched order totals.', 1;
IF EXISTS (
    SELECT 1 FROM dbo.OrderItems
    WHERE Quantity <= 0 OR LineTotal <> UnitPrice * Quantity
       OR UnitPrice <> ROUND(OriginalUnitPrice * (100 - COALESCE(DiscountPercent, 0)) / 100, 2)
)
    THROW 51007, 'Invalid historical price or quantity.', 1;
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE is_disabled = 1 OR is_not_trusted = 1)
    OR EXISTS (SELECT 1 FROM sys.check_constraints WHERE is_disabled = 1 OR is_not_trusted = 1)
    THROW 51008, 'A foreign key or check constraint is not active and trusted.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.Orders
    WHERE (Status = 'Cancelled' AND (CancelledAt IS NULL OR PaymentSucceeded = 0
        OR RefundedAmount IS NULL OR RefundedAmount <> Total))
       OR (Status <> 'Cancelled' AND (CancelledAt IS NOT NULL OR RefundedAmount IS NOT NULL OR CancellationReason IS NOT NULL))
)
    THROW 51009, 'Cancellation or simulated refund does not match the payment.', 1;
IF EXISTS (
    SELECT 1 FROM dbo.ProductReviews r
    WHERE r.Rating NOT BETWEEN 1 AND 5 OR NOT EXISTS (
        SELECT 1 FROM dbo.Orders o JOIN dbo.OrderItems i ON i.OrderId = o.Id
        WHERE o.CustomerId = r.CustomerId AND i.ProductId = r.ProductId
            AND o.PaymentSucceeded = 1 AND o.Status = 'Delivered')
)
    THROW 51010, 'Review lacks a valid rating or a delivered purchase.', 1;
IF EXISTS (SELECT 1 FROM dbo.ProductReviews GROUP BY ProductId, CustomerId HAVING COUNT(*) > 1)
    THROW 51011, 'Duplicate product review.', 1;

SELECT COUNT(*) AS PaidOrders, COALESCE(SUM(Total), 0) AS NetSales
FROM dbo.Orders WHERE PaymentSucceeded = 1 AND Status <> 'Cancelled';
SELECT COUNT(*) AS CancelledOrders, COALESCE(SUM(RefundedAmount), 0) AS SimulatedRefunds
FROM dbo.Orders WHERE Status = 'Cancelled';
-- Earlier orders have no contact snapshot. A new snapshot must be complete.
IF EXISTS (
    SELECT 1 FROM dbo.Orders
    WHERE (RecipientName IS NOT NULL OR DeliveryPhone IS NOT NULL OR DeliveryAddress IS NOT NULL
        OR City IS NOT NULL OR PostalCode IS NOT NULL)
      AND (RecipientName IS NULL OR DeliveryPhone IS NULL OR DeliveryAddress IS NULL
        OR City IS NULL OR PostalCode IS NULL OR LEN(PostalCode) <> 7 OR PostalCode LIKE '%[^0-9]%')
)
    THROW 51012, 'Incomplete delivery snapshot.', 1;
PRINT 'PASS Catalog, carts, totals, refunds, reviews, delivery and relational constraints.';
