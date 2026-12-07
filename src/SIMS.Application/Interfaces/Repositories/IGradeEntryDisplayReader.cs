using SIMS.Application.Contracts.Grades;

namespace SIMS.Application.Interfaces.Repositories;

public interface IGradeEntryDisplayReader
{
    Task<IReadOnlyList<GradeEntryDisplay>> GetEntryDisplayAsync(
        int gradeSheetId,
        long? gradeEntryId,
        CancellationToken cancellationToken = default);
}
