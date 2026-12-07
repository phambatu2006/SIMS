
namespace SIMS.Application.Contracts.RegistrationPeriods;

public sealed class RegistrationPeriodDto
{
    public int RegistrationPeriodId { get; set; }

    public int SemesterId { get; set; }

    public string PeriodName { get; set; } = string.Empty;

    public DateTime StartAt { get; set; }

    public DateTime EndAt { get; set; }

    public string Status { get; set; } = string.Empty;
}
