
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.CourseSections;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Domain.CourseEnrollment;

namespace SIMS.Application.Services;

public sealed class CourseSectionService
    : ICourseSectionService
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly ICourseSectionRepository
        _sectionRepository;

    private readonly IUnitOfWork _unitOfWork;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public CourseSectionService(
        ICourseSectionRepository sectionRepository,
        IUnitOfWork unitOfWork)
    {
        _sectionRepository = sectionRepository
            ?? throw new ArgumentNullException(
                nameof(sectionRepository));

        _unitOfWork = unitOfWork
            ?? throw new ArgumentNullException(
                nameof(unitOfWork));
    }

    // ==========================================
    // 3. Get All Course Sections
    // ==========================================

    public async Task<IReadOnlyList<CourseSectionDto>>
        GetAllAsync(
            CancellationToken cancellationToken = default)
    {
        var sections = await _sectionRepository
            .GetAllAsync(cancellationToken);

        return sections
            .Select(MapToDto)
            .ToList();
    }

    // ==========================================
    // 4. Get Course Section By ID
    // ==========================================

    public async Task<CourseSectionDto?> GetByIdAsync(
        int sectionId,
        CancellationToken cancellationToken = default)
    {
        if (sectionId <= 0)
        {
            return null;
        }

        var section = await _sectionRepository
            .GetByIdAsync(
                sectionId,
                cancellationToken);

        return section == null
            ? null
            : MapToDto(section);
    }

    // ==========================================
    // 5. Get Course Section By Code
    // ==========================================

    public async Task<CourseSectionDto?> GetByCodeAsync(
        string sectionCode,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sectionCode))
        {
            return null;
        }

        var normalizedCode = sectionCode.Trim();

        var section = await _sectionRepository
            .GetByCodeAsync(
                normalizedCode,
                cancellationToken);

        return section == null
            ? null
            : MapToDto(section);
    }

    // ==========================================
    // 6. Search and Filter Course Sections
    // ==========================================

    public async Task<IReadOnlyList<CourseSectionDto>>
        SearchAsync(
            string? keyword,
            int? courseId,
            int? semesterId,
            int? lecturerId,
            string? status,
            CancellationToken cancellationToken = default)
    {
        // Normalize optional text.
        var normalizedKeyword =
            NormalizeOptionalText(keyword);

        var normalizedStatus =
            NormalizeOptionalText(status);

        // Validate filter IDs.
        ValidateOptionalId(courseId, "Course");

        ValidateOptionalId(semesterId, "Semester");

        ValidateOptionalId(lecturerId, "Lecturer");

        // Validate status filter length.
        if (normalizedStatus != null &&
            normalizedStatus.Length > 24)
        {
            throw new ValidationException(
                "Status cannot exceed 24 characters.");
        }

        // Execute repository search.
        var sections = await _sectionRepository
            .SearchAsync(
                normalizedKeyword,
                courseId,
                semesterId,
                lecturerId,
                normalizedStatus,
                cancellationToken);

        return sections
            .Select(MapToDto)
            .ToList();
    }

    // ==========================================
    // 7. Create Course Section
    // ==========================================

    public async Task<CourseSectionDto> CreateAsync(
        CreateCourseSectionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Step 1: Validate Data Annotations.
        ValidateRequest(request);

        // Step 2: Normalize input.
        var sectionCode = NormalizeRequiredText(
            request.SectionCode,
            "Section code",
            45);

        var status = NormalizeRequiredText(
            request.Status,
            "Status",
            24);

        // Step 3: Validate Capacity.
        ValidateCapacity(request.Capacity);

        // Step 4: Check duplicate Section Code.
        var codeExists = await _sectionRepository
            .CodeExistsAsync(
                sectionCode,
                cancellationToken: cancellationToken);

        if (codeExists)
        {
            throw new ValidationException(
                "Section code already exists.");
        }

        // Step 5: Validate Course.
        await ValidateCourseAsync(
            request.CourseId,
            cancellationToken);

        // Step 6: Validate Semester.
        await ValidateSemesterAsync(
            request.SemesterId,
            cancellationToken);

        // Step 7: Validate Lecturer.
        await ValidateLecturerAsync(
            request.LecturerId,
            cancellationToken);

        // Step 8: Create Domain Entity.
        var section = new CourseSection
        {
            SectionCode = sectionCode,
            CourseId = request.CourseId,
            SemesterId = request.SemesterId,
            LecturerId = request.LecturerId,
            Capacity = request.Capacity,
            Status = status
        };

        // Step 9: Register new section.
        await _sectionRepository
            .AddAsync(
                section,
                cancellationToken);

        // Step 10: Save to Database.
        await _unitOfWork
            .SaveChangesAsync(cancellationToken);

        // Step 11: Return DTO.
        return MapToDto(section);
    }

    // ==========================================
    // 8. Update Course Section
    // ==========================================

    public async Task<bool> UpdateAsync(
        UpdateCourseSectionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Step 1: Validate Data Annotations.
        ValidateRequest(request);

        // Step 2: Find existing section.
        var section = await _sectionRepository
            .GetByIdAsync(
                request.SectionId,
                cancellationToken);

        if (section == null)
        {
            return false;
        }

        // Step 3: Normalize input.
        var sectionCode = NormalizeRequiredText(
            request.SectionCode,
            "Section code",
            45);

        var status = NormalizeRequiredText(
            request.Status,
            "Status",
            24);

        // Step 4: Validate Capacity.
        ValidateCapacity(request.Capacity);

        // Step 5: Check duplicate Section Code.
        // Exclude the current section ID.
        var codeExists = await _sectionRepository
            .CodeExistsAsync(
                sectionCode,
                excludeSectionId: section.SectionId,
                cancellationToken: cancellationToken);

        if (codeExists)
        {
            throw new ValidationException(
                "Section code already exists.");
        }

        // Step 6: Validate Course.
        await ValidateCourseAsync(
            request.CourseId,
            cancellationToken);

        // Step 7: Validate Semester.
        await ValidateSemesterAsync(
            request.SemesterId,
            cancellationToken);

        // Step 8: Validate Lecturer.
        await ValidateLecturerAsync(
            request.LecturerId,
            cancellationToken);

        // Step 9: Update Domain Entity.
        section.SectionCode = sectionCode;
        section.CourseId = request.CourseId;
        section.SemesterId = request.SemesterId;
        section.LecturerId = request.LecturerId;
        section.Capacity = request.Capacity;
        section.Status = status;

        // Step 10: Mark entity for update.
        _sectionRepository.Update(section);

        // Step 11: Save changes.
        await _unitOfWork
            .SaveChangesAsync(cancellationToken);

        return true;
    }

    // ==========================================
    // 9. Validate Data Annotations
    // ==========================================

    private static void ValidateRequest<T>(T request)
        where T : class
    {
        var context = new ValidationContext(request);

        Validator.ValidateObject(
            request,
            context,
            validateAllProperties: true);
    }

    // ==========================================
    // 10. Normalize Required Text
    // ==========================================

    private static string NormalizeRequiredText(
        string? value,
        string fieldName,
        int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ValidationException(
                $"{fieldName} is required.");
        }

        var normalizedValue = value.Trim();

        if (normalizedValue.Length > maxLength)
        {
            throw new ValidationException(
                $"{fieldName} cannot exceed " +
                $"{maxLength} characters.");
        }

        return normalizedValue;
    }

    // ==========================================
    // 11. Normalize Optional Text
    // ==========================================

    private static string? NormalizeOptionalText(
        string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }

    // ==========================================
    // 12. Validate Optional Filter ID
    // ==========================================

    private static void ValidateOptionalId(
        int? id,
        string fieldName)
    {
        if (id.HasValue && id.Value <= 0)
        {
            throw new ValidationException(
                $"Invalid {fieldName.ToLowerInvariant()} ID.");
        }
    }

    // ==========================================
    // 13. Validate Capacity
    // ==========================================

    private static void ValidateCapacity(int capacity)
    {
        if (capacity <= 0)
        {
            throw new ValidationException(
                "Capacity must be greater than zero.");
        }
    }

    // ==========================================
    // 14. Validate Course Exists
    // ==========================================

    private async Task ValidateCourseAsync(
        int courseId,
        CancellationToken cancellationToken)
    {
        if (courseId <= 0)
        {
            throw new ValidationException(
                "Invalid course ID.");
        }

        var exists = await _sectionRepository
            .CourseExistsAsync(
                courseId,
                cancellationToken);

        if (!exists)
        {
            throw new ValidationException(
                "Course does not exist.");
        }
    }

    // ==========================================
    // 15. Validate Semester Exists
    // ==========================================

    private async Task ValidateSemesterAsync(
        int semesterId,
        CancellationToken cancellationToken)
    {
        if (semesterId <= 0)
        {
            throw new ValidationException(
                "Invalid semester ID.");
        }

        var exists = await _sectionRepository
            .SemesterExistsAsync(
                semesterId,
                cancellationToken);

        if (!exists)
        {
            throw new ValidationException(
                "Semester does not exist.");
        }
    }

    // ==========================================
    // 16. Validate Lecturer Exists
    // ==========================================

    private async Task ValidateLecturerAsync(
        int lecturerId,
        CancellationToken cancellationToken)
    {
        if (lecturerId <= 0)
        {
            throw new ValidationException(
                "Invalid lecturer ID.");
        }

        var exists = await _sectionRepository
            .LecturerExistsAsync(
                lecturerId,
                cancellationToken);

        if (!exists)
        {
            throw new ValidationException(
                "Lecturer does not exist.");
        }
    }

    // ==========================================
    // 17. Map Entity to DTO
    // ==========================================

    private static CourseSectionDto MapToDto(
        CourseSection section)
    {
        return new CourseSectionDto
        {
            SectionId = section.SectionId,
            SectionCode = section.SectionCode,
            CourseId = section.CourseId,
            SemesterId = section.SemesterId,
            LecturerId = section.LecturerId,
            Capacity = section.Capacity,
            Status = section.Status
        };
    }
}
