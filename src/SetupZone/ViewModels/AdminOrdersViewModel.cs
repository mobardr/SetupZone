using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SetupZone.Models;

namespace SetupZone.ViewModels;

public record AdminOrderRow(Order Order, string CustomerName, string? Email);

public class AdminOrdersViewModel
{
    [StringLength(256)]
    public string? Search { get; set; }
    [StringLength(450)]
    public string? CustomerId { get; set; }
    public OrderStatus? Status { get; set; }

    [BindNever]
    public List<AdminOrderRow> Orders { get; set; } = [];
}
