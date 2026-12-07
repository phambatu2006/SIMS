
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.RegistrationPeriods;

public sealed class UpdateRegistrationPeriodStatusRequest
{
    [Range(1, int.MaxValue)]
    public int RegistrationPeriodId { get; set; }

    [Required(ErrorMessage = "Status is required.")]
    [StringLength(24)]
    [RegularExpression(
        "^(Planned|Open|Closed)$",
        ErrorMessage =
            "Status must be Planned, Open or Closed.")]
    public string Status { get; set; } = string.Empty;
}
