
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces.Repositories;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class GradeOwnershipRepository
    : IGradeOwnershipRepository
{
    // ==========================================
    // 1. DEPENDENCIES
    // ==========================================

    private readonly SIMSDbContext _context;

    public GradeOwnershipRepository(
        SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 2. CHECK LECTURER COURSE SECTION
    // ==========================================

    public async Task<bool>
        IsLecturerAssignedToSectionAsync(
            int userId,
            int sectionId,
            CancellationToken cancellationToken = default)
    {
        if (userId <= 0 || sectionId <= 0)
        {
            return false;
        }

        // Match the LecturerId stored in
        // UserAccount with the LecturerId
        // assigned to CourseSection.

        return await (
            from user in _context.UserAccounts
                .AsNoTracking()

            join section in _context.CourseSections
                .AsNoTracking()
                on user.LecturerId
                equals (int?)section.LecturerId

            where user.UserId == userId
                  && user.LecturerId.HasValue
                  && section.SectionId == sectionId

            select section.SectionId
        ).AnyAsync(cancellationToken);
    }

    // ==========================================
    // 3. CHECK LECTURER GRADE SHEET
    // ==========================================

    public async Task<bool>
        IsLecturerAssignedToGradeSheetAsync(
            int userId,
            int gradeSheetId,
            CancellationToken cancellationToken = default)
    {
        if (userId <= 0 || gradeSheetId <= 0)
        {
            return false;
        }

        // Verify the account is linked to
        // the Lecturer assigned to the
        // CourseSection of this GradeSheet.

        return await (
            from user in _context.UserAccounts
                .AsNoTracking()

            join section in _context.CourseSections
                .AsNoTracking()
                on user.LecturerId
                equals (int?)section.LecturerId

            join sheet in _context.GradeSheets
                .AsNoTracking()
                on section.SectionId
                equals sheet.SectionId

            where user.UserId == userId
                  && user.LecturerId.HasValue
                  && sheet.GradeSheetId == gradeSheetId

            select sheet.GradeSheetId
        ).AnyAsync(cancellationToken);
    }

    // ==========================================
    // 4. CHECK STUDENT PUBLISHED GRADE
    // ==========================================

    public async Task<bool>
        CanStudentViewGradeEntryAsync(
            int userId,
            long gradeEntryId,
            CancellationToken cancellationToken = default)
    {
        if (userId <= 0 || gradeEntryId <= 0)
        {
            return false;
        }

        // Requirements:
        //
        // - UserAccount is linked to Student.
        // - Enrollment belongs to that Student.
        // - GradeEntry belongs to Enrollment.
        // - Enrollment and GradeSheet belong
        //   to the same CourseSection.
        // - GradeSheet is Published.

        return await (
            from user in _context.UserAccounts
                .AsNoTracking()

            join enrollment in _context.Enrollments
                .AsNoTracking()
                on user.StudentId
                equals (int?)enrollment.StudentId

            join entry in _context.GradeEntries
                .AsNoTracking()
                on enrollment.EnrollmentId
                equals entry.EnrollmentId

            join sheet in _context.GradeSheets
                .AsNoTracking()
                on entry.GradeSheetId
                equals sheet.GradeSheetId

            where user.UserId == userId
                  && user.StudentId.HasValue
                  && entry.GradeEntryId == gradeEntryId
                  && enrollment.SectionId == sheet.SectionId
                  && sheet.Status == "Published"

            select entry.GradeEntryId
        ).AnyAsync(cancellationToken);
    }
    // Faculty scope is required for AcademicApprover.
    // A matching, currently-effective database assignment is mandatory.
    public async Task<bool> IsAcademicApproverAssignedToGradeSheetFacultyAsync(
        int userId,
        int gradeSheetId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0 || gradeSheetId <= 0)
            return false;

        var now = DateTime.UtcNow;

        var gradeFacultyIds =
            from sheet in _context.GradeSheets.AsNoTracking()
            join section in _context.CourseSections.AsNoTracking()
                on sheet.SectionId equals section.SectionId
            join lecturer in _context.Lecturers.AsNoTracking()
                on section.LecturerId equals lecturer.LecturerId
            where sheet.GradeSheetId == gradeSheetId
            select lecturer.FacultyId;

        var facultyId = await gradeFacultyIds
            .FirstOrDefaultAsync(cancellationToken);

        if (facultyId <= 0)
            return false;

        var facultyKey = facultyId.ToString(
            System.Globalization.CultureInfo.InvariantCulture);

        return await _context.UserScopeAssignments
            .AsNoTracking()
            .AnyAsync(scope =>
                scope.UserId == userId
                && scope.ScopeType == "Faculty"
                && scope.ScopeReferenceId == facultyKey
                && scope.ValidFrom <= now
                && (scope.ValidTo == null || scope.ValidTo > now),
                cancellationToken);
    }
}
