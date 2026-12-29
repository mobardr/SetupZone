using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace SetupZone.ViewModels;

public record AdminCategoryRow(int Id, string Name, int ProductCount, int RemovedCount)
{
    public const int MinimumCategories = 4;
}

public class AdminCategoryForm
{
    [BindNever]
    public int? Id { get; set; }

    [Required(ErrorMessage = "Enter a category name."), StringLength(80)]
    [Display(Name = "Category name")]
    public string Name { get; set; } = string.Empty;
}
