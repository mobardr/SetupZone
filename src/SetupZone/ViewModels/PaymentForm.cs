using System.ComponentModel.DataAnnotations;

namespace SetupZone.ViewModels;

public class PaymentForm
{
    public Guid CheckoutId { get; set; }
    [Required]
    public string Review { get; set; } = "";
    [Required, RegularExpression("Success|Failure")]
    public string? Outcome { get; set; }
}
