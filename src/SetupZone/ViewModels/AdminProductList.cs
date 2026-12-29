using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SetupZone.Models;

namespace SetupZone.ViewModels;

public class AdminProductList
{
    [StringLength(100)]
    public string? Search { get; set; }

    public int? CategoryId { get; set; }

    [RegularExpression("visible|hidden|out-of-stock", ErrorMessage = "Select a valid product status.")]
    public string? Status { get; set; }

    [BindNever]
    public List<Category> Categories { get; set; } = [];

    [BindNever]
    public List<Product> Products { get; set; } = [];
}
