
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.Accounts;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Security;
using SIMS.Application.Interfaces.Services;
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Application.Services;

public sealed class UserAccountService : IUserAccountService
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly IUserAccountRepository
        _userAccountRepository;

    private readonly IPasswordHasher
        _passwordHasher;

    private readonly IUnitOfWork
        _unitOfWork;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public UserAccountService(
        IUserAccountRepository userAccountRepository,
        IPasswordHasher passwordHasher,
        IUnitOfWork unitOfWork)
    {
        _userAccountRepository = userAccountRepository
            ?? throw new ArgumentNullException(
                nameof(userAccountRepository));

        _passwordHasher = passwordHasher
            ?? throw new ArgumentNullException(
                nameof(passwordHasher));

        _unitOfWork = unitOfWork
            ?? throw new ArgumentNullException(
                nameof(unitOfWork));
    }

    // ==========================================
    // 3. Get All User Accounts
    // ==========================================

    public async Task<IReadOnlyList<UserAccountDto>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var accounts = await _userAccountRepository
            .GetAllAsync(cancellationToken);

        return accounts
            .Select(MapToDto)
            .ToList();
    }

    // ==========================================
    // 4. Get User Account By ID
    // ==========================================

    public async Task<UserAccountDto?> GetByIdAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
        {
            return null;
        }

        var account = await _userAccountRepository
            .GetByIdAsync(
                userId,
                cancellationToken);

        return account == null
            ? null
            : MapToDto(account);
    }

    // ==========================================
    // 5. Create User Account
    // ==========================================

    public async Task<UserAccountDto> CreateAsync(
        CreateUserAccountRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Step 1: Validate Data Annotations.
        Validator.ValidateObject(
            request,
            new ValidationContext(request),
            validateAllProperties: true);

        // Step 2: Normalize input.
        var username = request.Username.Trim();
        var status = request.Status.Trim();

        // Step 3: Validate username.
        if (string.IsNullOrWhiteSpace(username))
        {
            throw new ValidationException(
                "Username is required.");
        }

        if (username.Length > 100)
        {
            throw new ValidationException(
                "Username cannot exceed 100 characters.");
        }

        // Step 4: Validate password.
        if (string.IsNullOrWhiteSpace(request.Password))
        {
            throw new ValidationException(
                "Password is required.");
        }

        if (request.Password.Length < 8 ||
            request.Password.Length > 128)
        {
            throw new ValidationException(
                "Password must contain between 8 and 128 characters.");
        }

        if (request.Password != request.ConfirmPassword)
        {
            throw new ValidationException(
                "Passwords do not match.");
        }

        // Step 5: Validate account status.
        if (status != "Active" &&
            status != "Inactive")
        {
            throw new ValidationException(
                "Invalid account status.");
        }

        // Step 6: Prevent linking both profile types.
        if (request.StudentId.HasValue &&
            request.LecturerId.HasValue)
        {
            throw new ValidationException(
                "An account cannot be linked to both " +
                "a student and a lecturer profile.");
        }

        // Step 7: Check duplicate username.
        var existingAccount = await _userAccountRepository
            .GetByUsernameAsync(
                username,
                cancellationToken);

        if (existingAccount != null)
        {
            throw new ValidationException(
                "Username already exists.");
        }

        // Step 8: Check existing profile assignments.
        var accounts = await _userAccountRepository
            .GetAllAsync(cancellationToken);

        if (request.StudentId.HasValue &&
            accounts.Any(a =>
                a.StudentId == request.StudentId.Value))
        {
            throw new ValidationException(
                "This student already has a user account.");
        }

        if (request.LecturerId.HasValue &&
            accounts.Any(a =>
                a.LecturerId == request.LecturerId.Value))
        {
            throw new ValidationException(
                "This lecturer already has a user account.");
        }

        // Step 9: Hash password.
        var passwordHash = _passwordHasher
            .HashPassword(request.Password);

        // Step 10: Create Domain Entity.
        var account = new UserAccount
        {
            Username = username,
            PasswordHash = passwordHash,
            IsLocked = false,
            Status = status,
            StudentId = request.StudentId,
            LecturerId = request.LecturerId,

            // Generate a unique SecurityStamp
            // for each newly created account.
            SecurityStamp = Guid.NewGuid().ToString("D")
        };

        // Step 11: Register new account.
        await _userAccountRepository.AddAsync(
            account,
            cancellationToken);

        // Step 12: Commit changes.
        await _unitOfWork.SaveChangesAsync(
            cancellationToken);

        // Step 13: Return safe DTO.
        return MapToDto(account);
    }

    // ==========================================
    // 6. Map Entity To DTO
    // ==========================================

    private static UserAccountDto MapToDto(
        UserAccount account)
    {
        return new UserAccountDto
        {
            UserId = account.UserId,
            Username = account.Username,
            IsLocked = account.IsLocked,
            Status = account.Status,
            StudentId = account.StudentId,
            LecturerId = account.LecturerId
        };
    }
}
