
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.Courses;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Domain.CourseEnrollment;

namespace SIMS.Application.Services;

public sealed class CourseService : ICourseService
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly ICourseRepository _courseRepository;
    private readonly IUnitOfWork _unitOfWork;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public CourseService(
        ICourseRepository courseRepository,
        IUnitOfWork unitOfWork)
    {
        _courseRepository = courseRepository
            ?? throw new ArgumentNullException(
                nameof(courseRepository));

        _unitOfWork = unitOfWork
            ?? throw new ArgumentNullException(
                nameof(unitOfWork));
    }

    // ==========================================
    // 3. Get All Courses
    // ==========================================

    public async Task<IReadOnlyList<CourseDto>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var courses = await _courseRepository
            .GetAllAsync(cancellationToken);

        return courses
            .Select(MapToDto)
            .ToList();
    }

    // ==========================================
    // 4. Get Course By ID
    // ==========================================

    public async Task<CourseDto?> GetByIdAsync(
        int courseId,
        CancellationToken cancellationToken = default)
    {
        if (courseId <= 0)
        {
            return null;
        }

        var course = await _courseRepository
            .GetByIdAsync(
                courseId,
                cancellationToken);

        return course == null
            ? null
            : MapToDto(course);
    }

    // ==========================================
    // 5. Get Course By Code
    // ==========================================

    public async Task<CourseDto?> GetByCodeAsync(
        string courseCode,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(courseCode))
        {
            return null;
        }

        var normalizedCode = courseCode.Trim();

        var course = await _courseRepository
            .GetByCodeAsync(
                normalizedCode,
                cancellationToken);

        return course == null
            ? null
            : MapToDto(course);
    }

    // ==========================================
    // 6. Search Courses
    // ==========================================

    public async Task<IReadOnlyList<CourseDto>> SearchAsync(
        string? keyword,
        CancellationToken cancellationToken = default)
    {
        var normalizedKeyword =
            NormalizeOptionalText(keyword);

        var courses = await _courseRepository
            .SearchAsync(
                normalizedKeyword,
                cancellationToken);

        return courses
            .Select(MapToDto)
            .ToList();
    }

    // ==========================================
    // 7. Create Course
    // ==========================================

    public async Task<CourseDto> CreateAsync(
        CreateCourseRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Step 1: Validate Data Annotations.
        ValidateRequest(request);

        // Step 2: Normalize input.
        var courseCode = NormalizeRequiredText(
            request.CourseCode,
            "Course code",
            32);

        var courseName = NormalizeRequiredText(
            request.CourseName,
            "Course name",
            160);

        // Step 3: Validate credits.
        ValidateCredits(request.Credits);

        // Step 4: Check duplicate course code.
        var codeExists = await _courseRepository
            .CodeExistsAsync(
                courseCode,
                cancellationToken: cancellationToken);

        if (codeExists)
        {
            throw new ValidationException(
                "Course code already exists.");
        }

        // Step 5: Create Domain Entity.
        var course = new Course
        {
            CourseCode = courseCode,
            CourseName = courseName,
            Credits = request.Credits
        };

        // Step 6: Add new course.
        await _courseRepository
            .AddAsync(
                course,
                cancellationToken);

        // Step 7: Save changes.
        await _unitOfWork
            .SaveChangesAsync(cancellationToken);

        // Step 8: Return DTO.
        return MapToDto(course);
    }

    // ==========================================
    // 8. Update Course
    // ==========================================

    public async Task<bool> UpdateAsync(
        UpdateCourseRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Step 1: Validate request.
        ValidateRequest(request);

        // Step 2: Find existing course.
        var course = await _courseRepository
            .GetByIdAsync(
                request.CourseId,
                cancellationToken);

        if (course == null)
        {
            return false;
        }

        // Step 3: Normalize input.
        var courseCode = NormalizeRequiredText(
            request.CourseCode,
            "Course code",
            32);

        var courseName = NormalizeRequiredText(
            request.CourseName,
            "Course name",
            160);

        // Step 4: Validate credits.
        ValidateCredits(request.Credits);

        // Step 5: Check duplicate code.
        // Exclude the current course.
        var codeExists = await _courseRepository
            .CodeExistsAsync(
                courseCode,
                excludeCourseId: course.CourseId,
                cancellationToken: cancellationToken);

        if (codeExists)
        {
            throw new ValidationException(
                "Course code already exists.");
        }

        // Step 6: Update Domain Entity.
        course.CourseCode = courseCode;
        course.CourseName = courseName;
        course.Credits = request.Credits;

        // Step 7: Mark entity for update.
        _courseRepository.Update(course);

        // Step 8: Save changes.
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
    // 11. Validate Credits
    // ==========================================

    private static void ValidateCredits(int credits)
    {
        if (credits <= 0)
        {
            throw new ValidationException(
                "Credits must be greater than zero.");
        }
    }

    // ==========================================
    // 12. Normalize Optional Text
    // ==========================================

    private static string? NormalizeOptionalText(
        string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }

    // ==========================================
    // 13. Map Domain Entity To DTO
    // ==========================================

    private static CourseDto MapToDto(Course course)
    {
        return new CourseDto
        {
            CourseId = course.CourseId,
            CourseCode = course.CourseCode,
            CourseName = course.CourseName,
            Credits = course.Credits
        };
    }
}
