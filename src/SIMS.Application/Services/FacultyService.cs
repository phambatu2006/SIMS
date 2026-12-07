
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.Faculties;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Application.Services;

public sealed class FacultyService : IFacultyService
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly IFacultyRepository _facultyRepository;
    private readonly IUnitOfWork _unitOfWork;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public FacultyService(
        IFacultyRepository facultyRepository,
        IUnitOfWork unitOfWork)
    {
        _facultyRepository = facultyRepository
            ?? throw new ArgumentNullException(
                nameof(facultyRepository));

        _unitOfWork = unitOfWork
            ?? throw new ArgumentNullException(
                nameof(unitOfWork));
    }

    // ==========================================
    // 3. Get All Faculties
    // ==========================================

    public async Task<IReadOnlyList<FacultyDto>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var faculties = await _facultyRepository
            .GetAllAsync(cancellationToken);

        return faculties
            .Select(MapToDto)
            .ToList();
    }

    // ==========================================
    // 4. Get Faculty By ID
    // ==========================================

    public async Task<FacultyDto?> GetByIdAsync(
        int facultyId,
        CancellationToken cancellationToken = default)
    {
        if (facultyId <= 0)
        {
            return null;
        }

        var faculty = await _facultyRepository
            .GetByIdAsync(
                facultyId,
                cancellationToken);

        return faculty == null
            ? null
            : MapToDto(faculty);
    }

    // ==========================================
    // 5. Search Faculties
    // ==========================================

    public async Task<IReadOnlyList<FacultyDto>> SearchAsync(
        string? keyword,
        CancellationToken cancellationToken = default)
    {
        var normalizedKeyword =
            NormalizeOptionalText(keyword);

        var faculties = await _facultyRepository
            .SearchAsync(
                normalizedKeyword,
                cancellationToken);

        return faculties
            .Select(MapToDto)
            .ToList();
    }

    // ==========================================
    // 6. Create Faculty
    // ==========================================

    public async Task<FacultyDto> CreateAsync(
        CreateFacultyRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Step 1: Validate Data Annotations.
        ValidateRequest(request);

        // Step 2: Normalize faculty name.
        var facultyName =
            NormalizeFacultyName(request.FacultyName);

        // Step 3: Check duplicate faculty name.
        var nameExists = await _facultyRepository
            .NameExistsAsync(
                facultyName,
                cancellationToken: cancellationToken);

        if (nameExists)
        {
            throw new ValidationException(
                "Faculty name already exists.");
        }

        // Step 4: Create Domain Entity.
        var faculty = new Faculty
        {
            FacultyName = facultyName
        };

        // Step 5: Add faculty.
        await _facultyRepository
            .AddAsync(
                faculty,
                cancellationToken);

        // Step 6: Save changes.
        await _unitOfWork
            .SaveChangesAsync(cancellationToken);

        // Step 7: Return DTO.
        return MapToDto(faculty);
    }

    // ==========================================
    // 7. Update Faculty
    // ==========================================

    public async Task<bool> UpdateAsync(
        UpdateFacultyRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Step 1: Validate Data Annotations.
        ValidateRequest(request);

        // Step 2: Find existing faculty.
        var faculty = await _facultyRepository
            .GetByIdAsync(
                request.FacultyId,
                cancellationToken);

        if (faculty == null)
        {
            return false;
        }

        // Step 3: Normalize faculty name.
        var facultyName =
            NormalizeFacultyName(request.FacultyName);

        // Step 4: Check duplicate name.
        // Exclude current faculty ID.
        var nameExists = await _facultyRepository
            .NameExistsAsync(
                facultyName,
                excludeFacultyId: faculty.FacultyId,
                cancellationToken: cancellationToken);

        if (nameExists)
        {
            throw new ValidationException(
                "Faculty name already exists.");
        }

        // Step 5: Update Domain Entity.
        faculty.FacultyName = facultyName;

        // Step 6: Mark entity for update.
        _facultyRepository.Update(faculty);

        // Step 7: Save changes.
        await _unitOfWork
            .SaveChangesAsync(cancellationToken);

        return true;
    }

    // ==========================================
    // 8. Validate Request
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
    // 9. Normalize Faculty Name
    // ==========================================

    private static string NormalizeFacultyName(
        string? facultyName)
    {
        if (string.IsNullOrWhiteSpace(facultyName))
        {
            throw new ValidationException(
                "Faculty name is required.");
        }

        var normalizedName = facultyName.Trim();

        if (normalizedName.Length > 150)
        {
            throw new ValidationException(
                "Faculty name cannot exceed 150 characters.");
        }

        return normalizedName;
    }

    // ==========================================
    // 10. Normalize Optional Text
    // ==========================================

    private static string? NormalizeOptionalText(
        string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }

    // ==========================================
    // 11. Map Faculty To DTO
    // ==========================================

    private static FacultyDto MapToDto(
        Faculty faculty)
    {
        return new FacultyDto
        {
            FacultyId = faculty.FacultyId,
            FacultyName = faculty.FacultyName
        };
    }
}
