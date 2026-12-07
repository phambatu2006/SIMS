
using SIMS.Application.Contracts.Grades;

namespace SIMS.Application.Interfaces.Services;

public interface IGradeService
{
    // ==========================================
    // 1. GET ALL GRADE SHEETS
    // ==========================================

    Task<IReadOnlyList<GradeSheetDto>>
        GetAllSheetsAsync(
            CancellationToken cancellationToken = default);

    // ==========================================
    // 2. GET GRADE SHEET BY ID
    // ==========================================

    Task<GradeSheetDto?> GetSheetByIdAsync(
        int gradeSheetId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. GET GRADE SHEET BY SECTION
    // ==========================================

    Task<GradeSheetDto?> GetSheetBySectionIdAsync(
        int sectionId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 4. GET GRADE COMPONENTS
    // ==========================================

    Task<IReadOnlyList<GradeComponentDto>>
        GetComponentsByCourseIdAsync(
            int courseId,
            CancellationToken cancellationToken = default);

    // ==========================================
    // 5. GET GRADE ENTRIES
    // ==========================================

    Task<IReadOnlyList<GradeEntryDto>>
        GetEntriesBySheetIdAsync(
            int gradeSheetId,
            CancellationToken cancellationToken = default);

    // ==========================================
    // 6. GET GRADE ENTRY BY ID
    // ==========================================

    Task<GradeEntryDto?> GetEntryByIdAsync(
        long gradeEntryId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 7. GET GRADE CHANGE HISTORY
    // ==========================================

    Task<IReadOnlyList<GradeChangeHistoryDto>>
        GetChangeHistoryAsync(
            long gradeEntryId,
            CancellationToken cancellationToken = default);

    // ==========================================
    // 8. UPDATE GRADE SCORE
    // ==========================================

    Task<bool> UpdateScoreAsync(
        UpdateGradeEntryScoreRequest request,
        int performedByUserId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 9. CHANGE GRADE SHEET STATUS
    // ==========================================

    Task<bool> ChangeSheetStatusAsync(
        ChangeGradeSheetStatusRequest request,
        int performedByUserId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 10. APPROVE OR RETURN GRADE SHEET
    // ==========================================

    Task<bool> DecideApprovalAsync(
        GradeApprovalDecisionRequest request,
        int performedByUserId,
        CancellationToken cancellationToken = default);
}
