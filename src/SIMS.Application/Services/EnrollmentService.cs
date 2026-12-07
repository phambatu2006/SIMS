
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.Enrollments;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Domain.CourseEnrollment;

namespace SIMS.Application.Services;

public sealed class EnrollmentService : IEnrollmentService
{
    private const string Registered = "Registered";
    private const string Completed = "Completed";
    private const string Cancelled = "Cancelled";
    private const string Open = "Open";

    private readonly IEnrollmentRepository _repository;
    private readonly IEnrollmentRegistrationTransaction
        _transaction;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IEnrollmentGradeEntrySyncRepository? _gradeEntrySync;

    public EnrollmentService(
        IEnrollmentRepository repository,
        IEnrollmentRegistrationTransaction transaction,
        IUnitOfWork unitOfWork,
        IEnrollmentGradeEntrySyncRepository? gradeEntrySync = null)
    {
        _repository = repository ??
            throw new ArgumentNullException(nameof(repository));

        _transaction = transaction ??
            throw new ArgumentNullException(nameof(transaction));

        _unitOfWork = unitOfWork ??
            throw new ArgumentNullException(nameof(unitOfWork));

        // Optional to preserve existing service constructor callers and tests.
        _gradeEntrySync = gradeEntrySync;
    }

    // ==========================================
    // 1. Get All
    // ==========================================

    public async Task<IReadOnlyList<EnrollmentDto>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var enrollments = await _repository.GetAllAsync(
            cancellationToken);

        return enrollments.Select(MapToDto).ToList();
    }

    // ==========================================
    // 2. Get By ID
    // ==========================================

    public async Task<EnrollmentDto?> GetByIdAsync(
        long enrollmentId,
        CancellationToken cancellationToken = default)
    {
        if (enrollmentId <= 0)
            return null;

        var enrollment = await _repository.GetByIdAsync(
            enrollmentId,
            cancellationToken);

        return enrollment == null
            ? null
            : MapToDto(enrollment);
    }

    // ==========================================
    // 3. Search
    // ==========================================

    public async Task<IReadOnlyList<EnrollmentDto>> SearchAsync(
        int? studentId,
        int? sectionId,
        string? status,
        CancellationToken cancellationToken = default)
    {
        if (studentId.HasValue && studentId.Value <= 0)
            throw new ValidationException(
                "Invalid student ID.");

        if (sectionId.HasValue && sectionId.Value <= 0)
            throw new ValidationException(
                "Invalid section ID.");

        var normalizedStatus = string.IsNullOrWhiteSpace(status)
            ? null
            : status.Trim();

        if (normalizedStatus != null)
            ValidateStatus(normalizedStatus);

        var enrollments = await _repository.SearchAsync(
            studentId,
            sectionId,
            normalizedStatus,
            cancellationToken);

        return enrollments.Select(MapToDto).ToList();
    }

    // ==========================================
    // 4. Create Enrollment
    // ==========================================

    public async Task<EnrollmentDto> CreateAsync(
        CreateEnrollmentRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ValidateRequest(request);

        return await _transaction.ExecuteAsync(
            request.SectionId,
            async ct =>
            {
                // Check Student.
                var studentExists = await _repository
                    .StudentExistsAsync(request.StudentId, ct);

                if (!studentExists)
                    throw new ValidationException(
                        "Student does not exist.");

                // Check CourseSection.
                var section = await _repository.GetSectionAsync(
                    request.SectionId, ct);

                if (section == null)
                    throw new ValidationException(
                        "Course section does not exist.");

                // Only Open sections can accept enrollment.
                if (!string.Equals(
                    section.Status,
                    Open,
                    StringComparison.OrdinalIgnoreCase))
                {
                    throw new ValidationException(
                        "Course section is not open for registration.");
                }

                // Check duplicate active enrollment.
                var alreadyRegistered = await _repository
                    .ActiveEnrollmentExistsAsync(
                        request.StudentId,
                        request.SectionId,
                        cancellationToken: ct);

                if (alreadyRegistered)
                    throw new ValidationException(
                        "Student already has an active enrollment " +
                        "in this course section.");

                // Use school-local time, not browser time.
                var now = GetSchoolTime();

                // Find an active registration period.
                var periods = await _repository
                    .GetRegistrationPeriodsAsync(
                        section.SemesterId, ct);

                var registrationIsOpen = periods.Any(p =>
                    string.Equals(
                        p.Status,
                        Open,
                        StringComparison.OrdinalIgnoreCase)
                    && p.StartAt <= now
                    && p.EndAt >= now);

                if (!registrationIsOpen)
                    throw new ValidationException(
                        "Registration period is not open.");

                // Check capacity while holding the
                // transaction lock on this section.
                if (section.Capacity <= 0)
                    throw new ValidationException(
                        "Course section has invalid capacity.");

                var registeredCount = await _repository
                    .CountRegisteredAsync(
                        request.SectionId, ct);

                if (registeredCount >= section.Capacity)
                    throw new ValidationException(
                        "Course section is full.");

                var enrollment = new Enrollment
                {
                    StudentId = request.StudentId,
                    SectionId = request.SectionId,
                    RegisteredAt = now,
                    RegistrationStatus = Registered
                };

                await _repository.AddAsync(enrollment, ct);

                // First save allocates EnrollmentId inside the existing transaction.
                await _unitOfWork.SaveChangesAsync(ct);

                // New registrations must appear in an existing Draft grade sheet.
                // Any validation failure rolls back the enrollment transaction.
                if (_gradeEntrySync != null)
                {
                    await _gradeEntrySync.EnsureEntriesForNewEnrollmentAsync(
                        enrollment.EnrollmentId, request.SectionId, ct);
                    await _unitOfWork.SaveChangesAsync(ct);
                }

                return MapToDto(enrollment);
            },
            cancellationToken);
    }

    // ==========================================
    // 5. Update Registration Status
    // ==========================================

    public async Task<bool> UpdateStatusAsync(
        UpdateEnrollmentStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ValidateRequest(request);

        var newStatus = request.RegistrationStatus.Trim();

        ValidateStatus(newStatus);

        var enrollment = await _repository.GetByIdAsync(
            request.EnrollmentId,
            cancellationToken);

        if (enrollment == null)
            return false;

        var oldStatus = enrollment.RegistrationStatus;

        // No database write for unchanged status.
        if (string.Equals(
            oldStatus,
            newStatus,
            StringComparison.Ordinal))
        {
            return true;
        }

        // The initial workflow only allows:
        // Registered -> Cancelled
        // Registered -> Completed
        if (!string.Equals(
            oldStatus,
            Registered,
            StringComparison.Ordinal)
            ||
            (newStatus != Cancelled &&
             newStatus != Completed))
        {
            throw new ValidationException(
                "Invalid enrollment status transition.");
        }

        enrollment.RegistrationStatus = newStatus;

        _repository.Update(enrollment);

        await _unitOfWork.SaveChangesAsync(
            cancellationToken);

        return true;
    }

    // ==========================================
    // 6. Validate Data Annotations
    // ==========================================

    private static void ValidateRequest<T>(T request)
        where T : class
    {
        Validator.ValidateObject(
            request,
            new ValidationContext(request),
            validateAllProperties: true);
    }

    // ==========================================
    // 7. Validate Enrollment Status
    // ==========================================

    private static void ValidateStatus(string status)
    {
        if (status != Registered &&
            status != Completed &&
            status != Cancelled)
        {
            throw new ValidationException(
                "Registration status must be Registered, " +
                "Completed or Cancelled.");
        }
    }

    // ==========================================
    // 8. School Local Time
    // ==========================================

    private static DateTime GetSchoolTime()
    {
        // Vietnam standard time: UTC+7.
        // No daylight saving time.
        var vietnamTimeZone =
            TimeZoneInfo.CreateCustomTimeZone(
                "SIMS-Vietnam",
                TimeSpan.FromHours(7),
                "Vietnam Time",
                "Vietnam Time");

        return TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.UtcNow,
            vietnamTimeZone);
    }

    // ==========================================
    // 9. Entity -> DTO
    // ==========================================

    private static EnrollmentDto MapToDto(
        Enrollment enrollment)
    {
        return new EnrollmentDto
        {
            EnrollmentId = enrollment.EnrollmentId,
            StudentId = enrollment.StudentId,
            SectionId = enrollment.SectionId,
            RegisteredAt = enrollment.RegisteredAt,
            RegistrationStatus =
                enrollment.RegistrationStatus
        };
    }
}
