using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Schedules;

public sealed class ManageClassScheduleRequest : IValidatableObject
{
    public int ScheduleId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Select a course section.")]
    public int SectionId { get; set; }

    [Range(0, 6, ErrorMessage = "Day must be between Sunday and Saturday.")]
    public int DayOfWeek { get; set; } = 1;

    [Required]
    public TimeOnly StartTime { get; set; } = new(8, 0);

    [Required]
    public TimeOnly EndTime { get; set; } = new(10, 0);

    [Required, StringLength(50, MinimumLength = 1)]
    public string Room { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EndTime <= StartTime)
            yield return new ValidationResult("End time must be later than start time.",
                new[] { nameof(EndTime) });
        if (string.IsNullOrWhiteSpace(Room))
            yield return new ValidationResult("Room is required.", new[] { nameof(Room) });
    }
}
