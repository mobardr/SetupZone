using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SetupZone.Models;

namespace SetupZone.ViewModels;

public class AdminInventoryViewModel
{
    [StringLength(150)]
    public string? Search { get; set; }

    [RegularExpression("in-stock|out-of-stock", ErrorMessage = "Choose a stock status from the list.")]
    public string? Availability { get; set; }

    [BindNever]
    public List<Product> Products { get; set; } = [];
}

public class AdminInventoryUpdate
{
    [Required, RegularExpression("set|add")]
    public string Operation { get; set; } = string.Empty;

    [BindRequired, Range(0, int.MaxValue)]
    public int Quantity { get; set; }
}
