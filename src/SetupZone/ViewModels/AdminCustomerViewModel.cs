using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace SetupZone.ViewModels;

public class AdminCustomerViewModel
{
    [StringLength(256)]
    public string? Search { get; set; }

    [BindNever]
    public List<AdminCustomerRow> Customers { get; set; } = [];
}

public record AdminCustomerRow(string Id, string FirstName, string LastName, string? Email);
