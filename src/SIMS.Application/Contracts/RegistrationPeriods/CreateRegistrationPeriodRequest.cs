
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.RegistrationPeriods;

public sealed class CreateRegistrationPeriodRequest
    : IValidatableObject
{
    [Range(
        1,
        int.MaxValue,
        ErrorMessage = "Please select a valid semester.")]
    public int SemesterId { get; set; }

    [Required(ErrorMessage = "Period name is required.")]
    [StringLength(
        100,
        ErrorMessage = "Period name cannot exceed 100 characters.")]
    public string PeriodName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Start date is required.")]
    public DateTime StartAt { get; set; }

    [Required(ErrorMessage = "End date is required.")]
    public DateTime EndAt { get; set; }

    // New periods start as Planned.
    // Status changes are handled separately.

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (StartAt == default)
        {
            yield return new ValidationResult(
                "Please select a start date.",
                new[] { nameof(StartAt) });
        }

        if (EndAt == default)
        {
            yield return new ValidationResult(
                "Please select an end date.",
                new[] { nameof(EndAt) });
        }

        if (StartAt != default &&
            EndAt != default &&
            StartAt >= EndAt)
        {
            yield return new ValidationResult(
                "End date must be later than start date.",
                new[] { nameof(EndAt) });
        }
    }
}
