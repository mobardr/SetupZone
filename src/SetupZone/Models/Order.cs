using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace SetupZone.Models;

public enum OrderStatus { Pending, Processing, Shipped, Delivered, Cancelled }

public class Order
{
    public int Id { get; set; }
    public Guid CheckoutId { get; set; }
    public required string CustomerId { get; set; }
    public DateTimeOffset PurchasedAt { get; set; }
    // Orders created before delivery details were collected have no snapshot.
    [StringLength(121)] public string? RecipientName { get; set; }
    [StringLength(24)] public string? DeliveryPhone { get; set; }
    [StringLength(180)] public string? DeliveryAddress { get; set; }
    [StringLength(80)] public string? City { get; set; }
    [StringLength(7)] public string? PostalCode { get; set; }
    public bool IsBuyNow { get; set; }
    public bool PaymentSucceeded { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public DateTimeOffset? CancelledAt { get; set; }
    public string? CancellationReason { get; set; }
    [Precision(28, 2)]
    public decimal? RefundedAmount { get; set; }
    public bool CanCancel => PaymentSucceeded && Status is OrderStatus.Pending or OrderStatus.Processing;

    [Precision(28, 2)]
    public decimal Subtotal { get; set; }
    [Precision(28, 2)]
    public decimal Total { get; set; }
    public decimal Savings => Subtotal - Total;
    public List<OrderItem> Items { get; set; } = [];
}
