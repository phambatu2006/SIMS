
using SIMS.Domain.Grading;

namespace SIMS.Application.Interfaces.Repositories;

public interface IGradeApprovalRecordRepository
{
    // Add an approval decision to EF Core
    // change tracking.
    //
    // SaveChanges and transaction management
    // belong to the Service / UnitOfWork.

    Task AddAsync(
        ApprovalRecord approvalRecord,
        CancellationToken cancellationToken = default);

    // Read approval history for a GradeSheet.

    Task<IReadOnlyList<ApprovalRecord>>
        GetByGradeSheetIdAsync(
            int gradeSheetId,
            CancellationToken cancellationToken = default);
}
