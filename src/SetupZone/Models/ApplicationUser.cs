using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace SetupZone.Models;

public class ApplicationUser : IdentityUser
{
    [StringLength(180)] public string? DeliveryAddress { get; set; }
    [StringLength(80)] public string? City { get; set; }
    [StringLength(7)] public string? PostalCode { get; set; }

    [Required, StringLength(60)]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(60)]
    public string LastName { get; set; } = string.Empty;
}
