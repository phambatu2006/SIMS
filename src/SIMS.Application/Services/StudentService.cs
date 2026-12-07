
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.Common;
using SIMS.Application.Contracts.Students;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Application.Services;

public sealed class StudentService : IStudentService
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly IStudentRepository _studentRepository;
    private readonly IUnitOfWork _unitOfWork;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public StudentService(
        IStudentRepository studentRepository,
        IUnitOfWork unitOfWork)
    {
        _studentRepository = studentRepository
            ?? throw new ArgumentNullException(
                nameof(studentRepository));

        _unitOfWork = unitOfWork
            ?? throw new ArgumentNullException(
                nameof(unitOfWork));
    }

    // ==========================================
    // 3. Get All Students
    // ==========================================

    public async Task<IReadOnlyList<StudentDto>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var students = await _studentRepository
            .GetAllAsync(cancellationToken);

        return students
            .Select(MapToDto)
            .ToList();
    }

    // ==========================================
    // 4. Get Student By ID
    // ==========================================

    public async Task<StudentDto?> GetByIdAsync(
        int studentId,
        CancellationToken cancellationToken = default)
    {
        if (studentId <= 0)
        {
            return null;
        }

        var student = await _studentRepository
            .GetByIdAsync(
                studentId,
                cancellationToken);

        return student == null
            ? null
            : MapToDto(student);
    }

    // ==========================================
    // 5. Get Student By Code
    // ==========================================

    public async Task<StudentDto?> GetByCodeAsync(
        string studentCode,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(studentCode))
        {
            return null;
        }

        var student = await _studentRepository
            .GetByCodeAsync(
                studentCode.Trim(),
                cancellationToken);

        return student == null
            ? null
            : MapToDto(student);
    }

    // ==========================================
    // 6. Search & Filter Students
    // ==========================================

    public async Task<IReadOnlyList<StudentDto>> SearchAsync(
        StudentSearchRequest request,
        CancellationToken cancellationToken = default)
    {
        var students = await _studentRepository.SearchAsync(
            NormalizeSearchRequest(request),
            cancellationToken);

        return students.Select(MapToDto).ToList();
    }

    public async Task<PaginatedList<StudentDto>> GetPageAsync(
        StudentSearchRequest request,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var page = await _studentRepository.GetPageAsync(
            NormalizeSearchRequest(request), pageNumber, pageSize, cancellationToken);

        return new PaginatedList<StudentDto>(
            page.Items.Select(MapToDto).ToList(),
            page.TotalCount,
            page.PageNumber,
            page.PageSize);
    }

    private static StudentSearchRequest NormalizeSearchRequest(StudentSearchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Step 1: Normalize search conditions.
        // Do not modify the incoming request object.
        var normalizedRequest = new StudentSearchRequest
        {
            Keyword = string.IsNullOrWhiteSpace(request.Keyword)
                ? null
                : request.Keyword.Trim(),

            ClassId = request.ClassId,

            Status = string.IsNullOrWhiteSpace(request.Status)
                ? null
                : request.Status.Trim()
        };

        // Step 2: Validate normalized search conditions.
        ValidateRequest(normalizedRequest);
        return normalizedRequest;
    }

    // ==========================================
    // 7. Create Student
    // ==========================================

    public async Task<StudentDto> CreateAsync(
        CreateStudentRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Step 1: Validate request annotations.
        ValidateRequest(request);

        // Step 2: Normalize input.
        var studentCode = request.StudentCode.Trim();
        var fullName = request.FullName.Trim();
        var email = request.Email.Trim();
        var phone = NormalizePhone(request.Phone);
        var status = request.Status.Trim();

        ValidateRequiredText(
            studentCode,
            fullName,
            email,
            status);

        // Step 3: Check duplicate student code.
        var existingStudent = await _studentRepository
            .GetByCodeAsync(
                studentCode,
                cancellationToken);

        if (existingStudent != null)
        {
            throw new ValidationException(
                "Student code already exists.");
        }

        // Step 4: Check duplicate email.
        var emailExists = await _studentRepository
            .EmailExistsAsync(
                email,
                cancellationToken: cancellationToken);

        if (emailExists)
        {
            throw new ValidationException(
                "Student email already exists.");
        }

        // Step 5: Check administrative class.
        var classExists = await _studentRepository
            .ClassExistsAsync(
                request.ClassId,
                cancellationToken);

        if (!classExists)
        {
            throw new ValidationException(
                "Administrative class does not exist.");
        }

        // Step 6: Create Domain Entity.
        var student = new Student
        {
            StudentCode = studentCode,
            FullName = fullName,
            Email = email,
            Phone = phone,
            ClassId = request.ClassId,
            Status = status
        };

        // Step 7: Register new entity.
        await _studentRepository.AddAsync(
            student,
            cancellationToken);

        // Step 8: Save changes.
        await _unitOfWork.SaveChangesAsync(
            cancellationToken);

        // Step 9: Return DTO.
        return MapToDto(student);
    }

    // ==========================================
    // 8. Update Student
    // ==========================================

    public async Task<bool> UpdateAsync(
        UpdateStudentRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Step 1: Validate request annotations.
        ValidateRequest(request);

        // Step 2: Find existing student.
        var student = await _studentRepository
            .GetByIdAsync(
                request.StudentId,
                cancellationToken);

        if (student == null)
        {
            return false;
        }

        // Step 3: Normalize input.
        var studentCode = request.StudentCode.Trim();
        var fullName = request.FullName.Trim();
        var email = request.Email.Trim();
        var phone = NormalizePhone(request.Phone);
        var status = request.Status.Trim();

        ValidateRequiredText(
            studentCode,
            fullName,
            email,
            status);

        // Step 4: Check duplicate student code.
        var existingCode = await _studentRepository
            .GetByCodeAsync(
                studentCode,
                cancellationToken);

        if (existingCode != null &&
            existingCode.StudentId != student.StudentId)
        {
            throw new ValidationException(
                "Student code already exists.");
        }

        // Step 5: Check duplicate email.
        // Exclude the current student.
        var emailExists = await _studentRepository
            .EmailExistsAsync(
                email,
                excludeStudentId: student.StudentId,
                cancellationToken: cancellationToken);

        if (emailExists)
        {
            throw new ValidationException(
                "Student email already exists.");
        }

        // Step 6: Check administrative class.
        var classExists = await _studentRepository
            .ClassExistsAsync(
                request.ClassId,
                cancellationToken);

        if (!classExists)
        {
            throw new ValidationException(
                "Administrative class does not exist.");
        }

        // Step 7: Update Domain Entity.
        student.StudentCode = studentCode;
        student.FullName = fullName;
        student.Email = email;
        student.Phone = phone;
        student.ClassId = request.ClassId;
        student.Status = status;

        // Step 8: Mark entity for update.
        _studentRepository.Update(student);

        // Step 9: Save changes.
        await _unitOfWork.SaveChangesAsync(
            cancellationToken);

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
        string studentCode,
        string fullName,
        string email,
        string status)
    {
        if (string.IsNullOrWhiteSpace(studentCode))
        {
            throw new ValidationException(
                "Student code is required.");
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
    // 11. Normalize Phone
    // ==========================================

    private static string? NormalizePhone(
        string? phone)
    {
        return string.IsNullOrWhiteSpace(phone)
            ? null
            : phone.Trim();
    }

    // ==========================================
    // 12. Map Domain Entity To DTO
    // ==========================================

    private static StudentDto MapToDto(
        Student student)
    {
        return new StudentDto
        {
            StudentId = student.StudentId,
            StudentCode = student.StudentCode,
            FullName = student.FullName,
            Email = student.Email,
            Phone = student.Phone,
            ClassId = student.ClassId,
            Status = student.Status
        };
    }
}
