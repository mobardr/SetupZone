using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace SetupZone.Models;

// Receipt data stays independent of later product edits and visibility changes.
public class OrderItem
{
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int ProductId { get; set; }

    [StringLength(150)]
    public required string ProductName { get; set; }
    [StringLength(200)]
    public required string ImagePath { get; set; }
    public int? ImageTile { get; set; }
    public int Quantity { get; set; }
    [Precision(18, 2)]
    public decimal OriginalUnitPrice { get; set; }
    [Precision(5, 2)]
    public decimal? DiscountPercent { get; set; }
    [Precision(18, 2)]
    public decimal UnitPrice { get; set; }
    [Precision(28, 2)]
    public decimal LineTotal { get; set; }
}
