using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using SetupZone.Models;
using SetupZone.Services;

namespace SetupZone.ViewModels;

public class AdminDiscountForm : IValidatableObject
{
    // The admin enters wall-clock times in the store's time zone.
    private static readonly TimeZoneInfo StoreZone = StoreTime.Zone;

    public static DateTime? LocalTime(DateTimeOffset? instant) =>
        instant.HasValue ? StoreTime.Local(instant.Value) : null;

    [BindNever, ValidateNever]
    public Product Product { get; set; } = null!;

    [Required, Display(Name = "Discount (%)")]
    [Range(typeof(decimal), "0.01", "99.99", ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Enter a discount between 0.01% and 99.99%.")]
    public decimal? Percent { get; set; }

    [Required, Display(Name = "Starts")]
    public DateTime? Start { get; set; }

    [Required, Display(Name = "Ends")]
    public DateTime? End { get; set; }

    public DateTimeOffset StartUtc() => TimeZoneInfo.ConvertTimeToUtc(Start!.Value, StoreZone);
    public DateTimeOffset EndUtc() => TimeZoneInfo.ConvertTimeToUtc(End!.Value, StoreZone);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Percent is decimal percent && decimal.Round(percent, 2) != percent)
            yield return new ValidationResult("Use at most two decimal places.", [nameof(Percent)]);

        if (Start is not DateTime start || End is not DateTime end) yield break;
        if (!ValidTime(start) || !ValidTime(end))
        {
            yield return new ValidationResult("Choose local dates and times outside the daylight saving transition.");
            yield break;
        }
        if (EndUtc() <= StartUtc())
            yield return new ValidationResult("The end must be after the start.", [nameof(End)]);
        else if (EndUtc() - StartUtc() > TimeSpan.FromDays(7))
            yield return new ValidationResult("Discounts cannot last more than seven days (168 hours).", [nameof(End)]);
    }

    private static bool ValidTime(DateTime time) =>
        time.Kind == DateTimeKind.Unspecified && time.Year is > 1 and < 9999 &&
        !StoreZone.IsInvalidTime(time) && !StoreZone.IsAmbiguousTime(time);
}
