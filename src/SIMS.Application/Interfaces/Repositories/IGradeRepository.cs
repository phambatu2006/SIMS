
using SIMS.Domain.Grading;

namespace SIMS.Application.Interfaces.Repositories;

public interface IGradeRepository
{
    // ==========================================
    // 1. GRADE SHEET
    // ==========================================

    // Get all GradeSheets
    Task<IReadOnlyList<GradeSheet>> GetAllSheetsAsync(
        CancellationToken cancellationToken = default);

    // Get GradeSheet by ID
    Task<GradeSheet?> GetSheetByIdAsync(
        int gradeSheetId,
        CancellationToken cancellationToken = default);

    // Get GradeSheet by CourseSection
    Task<GradeSheet?> GetSheetBySectionIdAsync(
        int sectionId,
        CancellationToken cancellationToken = default);


    // ==========================================
    // 2. GRADE COMPONENT
    // ==========================================

    // Get grading components of a Course
    Task<IReadOnlyList<GradeComponent>> GetComponentsByCourseIdAsync(
        int courseId,
        CancellationToken cancellationToken = default);

    // Get GradeComponent by ID
    Task<GradeComponent?> GetComponentByIdAsync(
        int componentId,
        CancellationToken cancellationToken = default);


    // ==========================================
    // 3. GRADE ENTRY
    // ==========================================

    // Get entries belonging to a GradeSheet
    Task<IReadOnlyList<GradeEntry>> GetEntriesBySheetIdAsync(
        int gradeSheetId,
        CancellationToken cancellationToken = default);

    // Get a single GradeEntry
    Task<GradeEntry?> GetEntryByIdAsync(
        long gradeEntryId,
        CancellationToken cancellationToken = default);

    // Update an existing grade entry
    void UpdateEntry(
        GradeEntry gradeEntry);


    // ==========================================
    // 4. GRADE CHANGE HISTORY
    // ==========================================

    // Get change history of a GradeEntry
    Task<IReadOnlyList<GradeChangeHistory>>
        GetChangeHistoryByEntryIdAsync(
            long gradeEntryId,
            CancellationToken cancellationToken = default);

    // Add grade change history
    Task AddChangeHistoryAsync(
        GradeChangeHistory history,
        CancellationToken cancellationToken = default);


    // ==========================================
    // 5. APPROVAL RECORD
    // ==========================================

    // Get approval history of a GradeSheet
    Task<IReadOnlyList<ApprovalRecord>>
        GetApprovalRecordsBySheetIdAsync(
            int gradeSheetId,
            CancellationToken cancellationToken = default);

    // Add approval decision record
    Task AddApprovalRecordAsync(
        ApprovalRecord approvalRecord,
        CancellationToken cancellationToken = default);


    // ==========================================
    // 6. DATA VALIDATION
    // ==========================================

    // Check whether a GradeEntry belongs to
    // the correct GradeSheet, Enrollment and Course.
    Task<bool> IsGradeEntryConsistentAsync(
        long gradeEntryId,
        CancellationToken cancellationToken = default);

    // Check whether a UserAccount exists
    Task<bool> UserAccountExistsAsync(
        int userId,
        CancellationToken cancellationToken = default);


    // ==========================================
    // 7. GRADE SHEET UPDATE
    // ==========================================

    // Update GradeSheet status and timestamps
    void UpdateSheet(
        GradeSheet gradeSheet);
}
