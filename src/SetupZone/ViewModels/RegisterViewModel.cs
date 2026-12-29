using System.ComponentModel.DataAnnotations;

namespace SetupZone.ViewModels;

public class RegisterViewModel
{
    [Display(Name = "First Name")]
    [Required, StringLength(60)]
    public string FirstName { get; set; } = string.Empty;

    [Display(Name = "Last Name")]
    [Required, StringLength(60)]
    public string LastName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(254), RegularExpression(ContactRules.Email, ErrorMessage = ContactRules.EmailError)]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Phone number"), RegularExpression(ContactRules.Phone, ErrorMessage = ContactRules.PhoneError)]
    public string? PhoneNumber { get; set; }

    [Required, DataType(DataType.Password), StringLength(128, MinimumLength = 8)]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Confirm Password")]
    [Required, DataType(DataType.Password), StringLength(128)]
    [Compare(nameof(Password), ErrorMessage = "The passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
}
