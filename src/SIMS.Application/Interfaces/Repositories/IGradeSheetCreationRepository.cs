using SIMS.Application.Contracts.Grades;

namespace SIMS.Application.Interfaces.Repositories;

/// <summary>Atomic grade-sheet creation, implemented using the existing SIMSDbContext.</summary>
public interface IGradeSheetCreationRepository
{
    Task<IReadOnlyList<GradeSheetCreationCandidate>> GetCandidatesAsync(
        CancellationToken cancellationToken = default);

    Task<GradeSheetCreationResult> CreateAsync(
        int sectionId,
        CancellationToken cancellationToken = default);
}
