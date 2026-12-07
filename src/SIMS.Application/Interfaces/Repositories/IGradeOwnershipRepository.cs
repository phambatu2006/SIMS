
using System.Threading;
using System.Threading.Tasks;

namespace SIMS.Application.Interfaces.Repositories;

public interface IGradeOwnershipRepository
{
    // ==========================================
    // 1. LECTURER OWNS COURSE SECTION
    // ==========================================

    Task<bool> IsLecturerAssignedToSectionAsync(
        int userId,
        int sectionId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. LECTURER OWNS GRADE SHEET
    // ==========================================

    Task<bool> IsLecturerAssignedToGradeSheetAsync(
        int userId,
        int gradeSheetId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. STUDENT OWNS PUBLISHED GRADE ENTRY
    // ==========================================

    Task<bool> CanStudentViewGradeEntryAsync(
        int userId,
        long gradeEntryId,
        CancellationToken cancellationToken = default);
    // Default-deny implementation preserves existing test fakes.
    // The production repository overrides this with a database check.
    Task<bool> IsAcademicApproverAssignedToGradeSheetFacultyAsync(
        int userId,
        int gradeSheetId,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(false);
    }
}
