
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.Lecturers;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Application.Services;

public sealed class LecturerService : ILecturerService
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly ILecturerRepository _lecturerRepository;
    private readonly IUnitOfWork _unitOfWork;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public LecturerService(
        ILecturerRepository lecturerRepository,
        IUnitOfWork unitOfWork)
    {
        _lecturerRepository = lecturerRepository
            ?? throw new ArgumentNullException(
                nameof(lecturerRepository));

        _unitOfWork = unitOfWork
            ?? throw new ArgumentNullException(
                nameof(unitOfWork));
    }

    // ==========================================
    // 3. Get All Lecturers
    // ==========================================

    public async Task<IReadOnlyList<LecturerDto>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var lecturers = await _lecturerRepository
            .GetAllAsync(cancellationToken);

        return lecturers
            .Select(MapToDto)
            .ToList();
    }

    // ==========================================
    // 4. Get Lecturer By ID
    // ==========================================

    public async Task<LecturerDto?> GetByIdAsync(
        int lecturerId,
        CancellationToken cancellationToken = default)
    {
        if (lecturerId <= 0)
        {
            return null;
        }

        var lecturer = await _lecturerRepository
            .GetByIdAsync(
                lecturerId,
                cancellationToken);

        return lecturer == null
            ? null
            : MapToDto(lecturer);
    }

    // ==========================================
    // 5. Get Lecturer By Code
    // ==========================================

    public async Task<LecturerDto?> GetByCodeAsync(
        string lecturerCode,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(lecturerCode))
        {
            return null;
        }

        var lecturer = await _lecturerRepository
            .GetByCodeAsync(
                lecturerCode.Trim(),
                cancellationToken);

        return lecturer == null
            ? null
            : MapToDto(lecturer);
    }

    // ==========================================
    // 6. Search and Filter Lecturers
    // ==========================================

    public async Task<IReadOnlyList<LecturerDto>> SearchAsync(
        string? keyword,
        int? facultyId,
        string? status,
        CancellationToken cancellationToken = default)
    {
        var normalizedKeyword =
            NormalizeOptionalText(keyword);

        var normalizedStatus =
            NormalizeOptionalText(status);

        // Validate faculty filter.
        if (facultyId.HasValue &&
            facultyId.Value <= 0)
        {
            throw new ValidationException(
                "Invalid faculty ID.");
        }

        // Validate status filter.
        if (normalizedStatus != null)
        {
            ValidateStatus(normalizedStatus);
        }

        // Execute repository search.
        var lecturers = await _lecturerRepository
            .SearchAsync(
                normalizedKeyword,
                facultyId,
                normalizedStatus,
                cancellationToken);

        return lecturers
            .Select(MapToDto)
            .ToList();
    }

    // ==========================================
    // 7. Create Lecturer
    // ==========================================

    public async Task<LecturerDto> CreateAsync(
        CreateLecturerRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Step 1: Validate Data Annotations.
        ValidateRequest(request);

        // Step 2: Normalize input.
        var lecturerCode = request.LecturerCode.Trim();
        var fullName = request.FullName.Trim();
        var email = request.Email.Trim();
        var status = request.Status.Trim();

        // Step 3: Validate required fields.
        ValidateRequiredText(
            lecturerCode,
            fullName,
            email,
            status);

        // Step 4: Validate lecturer status.
        ValidateStatus(status);

        // Step 5: Check duplicate lecturer code.
        var codeExists = await _lecturerRepository
            .CodeExistsAsync(
                lecturerCode,
                cancellationToken: cancellationToken);

        if (codeExists)
        {
            throw new ValidationException(
                "Lecturer code already exists.");
        }

        // Step 6: Check duplicate email.
        var emailExists = await _lecturerRepository
            .EmailExistsAsync(
                email,
                cancellationToken: cancellationToken);

        if (emailExists)
        {
            throw new ValidationException(
                "Lecturer email already exists.");
        }

        // Step 7: Verify Faculty.
        var facultyExists = await _lecturerRepository
            .FacultyExistsAsync(
                request.FacultyId,
                cancellationToken);

        if (!facultyExists)
        {
            throw new ValidationException(
                "Faculty does not exist.");
        }

        // Step 8: Create Domain Entity.
        var lecturer = new Lecturer
        {
            LecturerCode = lecturerCode,
            FullName = fullName,
            Email = email,
            FacultyId = request.FacultyId,
            Status = status
        };

        // Step 9: Add entity.
        await _lecturerRepository
            .AddAsync(
                lecturer,
                cancellationToken);

        // Step 10: Save to database.
        await _unitOfWork
            .SaveChangesAsync(cancellationToken);

        // Step 11: Return DTO.
        return MapToDto(lecturer);
    }

    // ==========================================
    // 8. Update Lecturer
    // ==========================================

    public async Task<bool> UpdateAsync(
        UpdateLecturerRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Step 1: Validate input.
        ValidateRequest(request);

        // Step 2: Find existing lecturer.
        var lecturer = await _lecturerRepository
            .GetByIdAsync(
                request.LecturerId,
                cancellationToken);

        if (lecturer == null)
        {
            return false;
        }

        // Step 3: Normalize input.
        var lecturerCode = request.LecturerCode.Trim();
        var fullName = request.FullName.Trim();
        var email = request.Email.Trim();
        var status = request.Status.Trim();

        // Step 4: Validate required fields.
        ValidateRequiredText(
            lecturerCode,
            fullName,
            email,
            status);

        // Step 5: Validate lecturer status.
        ValidateStatus(status);

        // Step 6: Check duplicate lecturer code.
        var codeExists = await _lecturerRepository
            .CodeExistsAsync(
                lecturerCode,
                excludeLecturerId: lecturer.LecturerId,
                cancellationToken: cancellationToken);

        if (codeExists)
        {
            throw new ValidationException(
                "Lecturer code already exists.");
        }

        // Step 7: Check duplicate email.
        var emailExists = await _lecturerRepository
            .EmailExistsAsync(
                email,
                excludeLecturerId: lecturer.LecturerId,
                cancellationToken: cancellationToken);

        if (emailExists)
        {
            throw new ValidationException(
                "Lecturer email already exists.");
        }

        // Step 8: Verify Faculty.
        var facultyExists = await _lecturerRepository
            .FacultyExistsAsync(
                request.FacultyId,
                cancellationToken);

        if (!facultyExists)
        {
            throw new ValidationException(
                "Faculty does not exist.");
        }

        // Step 9: Update Domain Entity.
        lecturer.LecturerCode = lecturerCode;
        lecturer.FullName = fullName;
        lecturer.Email = email;
        lecturer.FacultyId = request.FacultyId;
        lecturer.Status = status;

        // Step 10: Mark entity for update.
        _lecturerRepository.Update(lecturer);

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
    // 10. Validate Required Text
    // ==========================================

    private static void ValidateRequiredText(
        string lecturerCode,
        string fullName,
        string email,
        string status)
    {
        if (string.IsNullOrWhiteSpace(lecturerCode))
        {
            throw new ValidationException(
                "Lecturer code is required.");
        }

        if (string.IsNullOrWhiteSpace(fullName))
        {
            throw new ValidationException(
                "Full name is required.");
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            throw new ValidationException(
                "Email is required.");
        }

        if (string.IsNullOrWhiteSpace(status))
        {
            throw new ValidationException(
                "Status is required.");
        }
    }

    // ==========================================
    // 11. Validate Lecturer Status
    // ==========================================

    private static void ValidateStatus(string status)
    {
        if (status != "Active" &&
            status != "Inactive")
        {
            throw new ValidationException(
                "Lecturer status must be Active or Inactive.");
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

    private static LecturerDto MapToDto(
        Lecturer lecturer)
    {
        return new LecturerDto
        {
            LecturerId = lecturer.LecturerId,
            LecturerCode = lecturer.LecturerCode,
            FullName = lecturer.FullName,
            Email = lecturer.Email,
            FacultyId = lecturer.FacultyId,
            Status = lecturer.Status
        };
    }
}
