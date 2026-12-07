
namespace SIMS.Application.Interfaces.Services;

public sealed record EnrollmentLookupItem(
    int Id,
    string DisplayName);

public interface IEnrollmentLookupService
{
    Task<IReadOnlyList<EnrollmentLookupItem>>
        GetStudentsAsync(
            CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EnrollmentLookupItem>>
        GetSectionsAsync(
            CancellationToken cancellationToken = default);
}
