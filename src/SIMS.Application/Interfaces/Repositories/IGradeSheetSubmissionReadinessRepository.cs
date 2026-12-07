
namespace SIMS.Application.Interfaces.Repositories;

public interface IGradeSheetSubmissionReadinessRepository
{
    // Check whether all grading data is complete
    // and consistent before submitting a sheet.
    //
    // Must be called within a GradeSheet transaction
    // when used for an actual status transition.

    Task<bool> IsReadyForSubmissionAsync(
        int gradeSheetId,
        CancellationToken cancellationToken = default);
}
