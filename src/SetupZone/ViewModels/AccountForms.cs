using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SetupZone.Models;

namespace SetupZone.ViewModels;

public static class ContactRules
{
    private const string DomainLabel = @"[a-zA-Z0-9](?:[a-zA-Z0-9\-]{0,61}[a-zA-Z0-9])?";
    public const string Email = @"(?=.{1,64}@)[a-zA-Z0-9_+\-]+(?:\.[a-zA-Z0-9_+\-]+)*@"
        + DomainLabel + @"(?:\." + DomainLabel + ")*";
    public const string EmailError = "Enter an email address such as ab@az or name@example.com.";
    public const string Phone = @"(?:0|\+972[ \-]?)(?:[23489]|[57][0-9])[ \-]?[0-9]{3}[ \-]?[0-9]{4}";
    public const string PhoneError = "Use an Israeli phone number, for example 050-1234567 or +972 50 123 4567.";
    public const string Postal = "[0-9]{7}";
}

public class ChangeEmailForm
{
    [Required, EmailAddress, StringLength(254), RegularExpression(ContactRules.Email, ErrorMessage = ContactRules.EmailError)]
    public string Email { get; set; } = "";

    [Required, DataType(DataType.Password), StringLength(128)]
    public string CurrentPassword { get; set; } = "";
}

public class NewPasswordForm
{
    [Required, DataType(DataType.Password), StringLength(128, MinimumLength = 8)]
    public string Password { get; set; } = "";

    [Required, DataType(DataType.Password), Compare(nameof(Password), ErrorMessage = "The passwords do not match.")]
    public string ConfirmPassword { get; set; } = "";
}

public class ChangePasswordForm : NewPasswordForm
{
    [Required, DataType(DataType.Password), StringLength(128)]
    public string CurrentPassword { get; set; } = "";
}

public class DeliveryForm
{
    [Display(Name = "Phone number"), RegularExpression(ContactRules.Phone, ErrorMessage = ContactRules.PhoneError)]
    public string? PhoneNumber { get; set; }

    [Display(Name = "Street address"), StringLength(180, MinimumLength = 4)]
    [RegularExpression(@".*\p{L}.*", ErrorMessage = "Enter a street name and delivery details.")]
    public string? DeliveryAddress { get; set => field = value?.Trim(); }

    [StringLength(80, MinimumLength = 2)]
    [RegularExpression(@".*\p{L}.*", ErrorMessage = "Enter a city name.")]
    public string? City { get; set => field = value?.Trim(); }

    [Display(Name = "Postal code"), RegularExpression(ContactRules.Postal, ErrorMessage = "Enter a seven-digit Israeli postal code.")]
    public string? PostalCode { get; set; }

    public void LoadContact(ApplicationUser user)
    {
        PhoneNumber = user.PhoneNumber;
        DeliveryAddress = user.DeliveryAddress;
        City = user.City;
        PostalCode = user.PostalCode;
    }
}

public class ProfileForm : DeliveryForm
{
    [Required, StringLength(60)]
    public string FirstName { get; set; } = "";
    [Required, StringLength(60)]
    public string LastName { get; set; } = "";
    [BindNever] public string? Email { get; set; }
}
