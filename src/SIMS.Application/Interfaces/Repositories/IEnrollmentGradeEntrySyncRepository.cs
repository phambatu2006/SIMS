namespace SIMS.Application.Interfaces.Repositories;

/// <summary>
/// Keeps grade entries in sync when a new enrollment is registered.
/// Historical entries are never removed when an enrollment is cancelled.
/// </summary>
public interface IEnrollmentGradeEntrySyncRepository
{
    Task EnsureEntriesForNewEnrollmentAsync(
        long enrollmentId,
        int sectionId,
        CancellationToken cancellationToken = default);
}
