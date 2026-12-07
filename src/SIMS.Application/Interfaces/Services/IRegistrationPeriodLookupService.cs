
namespace SIMS.Application.Interfaces.Services;

public sealed record RegistrationPeriodSemesterItem(
    int SemesterId,
    string DisplayName);

public interface IRegistrationPeriodLookupService
{
    Task<IReadOnlyList<RegistrationPeriodSemesterItem>>
        GetSemestersAsync(
            CancellationToken cancellationToken = default);
}
