
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.Accounts;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Domain.Security;

namespace SIMS.Application.Services;

public sealed class UserRoleAssignmentService
    : IUserRoleAssignmentService
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly IUserAccountRepository
        _userAccountRepository;

    private readonly IUserRoleAssignmentRepository
        _roleAssignmentRepository;

    private readonly IUnitOfWork
        _unitOfWork;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public UserRoleAssignmentService(
        IUserAccountRepository userAccountRepository,
        IUserRoleAssignmentRepository roleAssignmentRepository,
        IUnitOfWork unitOfWork)
    {
        _userAccountRepository = userAccountRepository
            ?? throw new ArgumentNullException(
                nameof(userAccountRepository));

        _roleAssignmentRepository = roleAssignmentRepository
            ?? throw new ArgumentNullException(
                nameof(roleAssignmentRepository));

        _unitOfWork = unitOfWork
            ?? throw new ArgumentNullException(
                nameof(unitOfWork));
    }

    // ==========================================
    // 3. Get Available Roles
    // ==========================================

    public async Task<IReadOnlyList<Role>> GetAllRolesAsync(
        CancellationToken cancellationToken = default)
    {
        return await _roleAssignmentRepository
            .GetAllRolesAsync(cancellationToken);
    }

    // ==========================================
    // 4. Assign Role
    // ==========================================

    public async Task AssignRoleAsync(
        AssignUserRoleRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Step 1: Validate request.
        Validator.ValidateObject(
            request,
            new ValidationContext(request),
            validateAllProperties: true);

        // Step 2: Check account.
        var account = await _userAccountRepository
            .GetByIdAsync(
                request.UserId,
                cancellationToken);

        if (account == null)
        {
            throw new ValidationException(
                "User account does not exist.");
        }

        // Step 3: Check role.
        var roleExists = await _roleAssignmentRepository
            .RoleExistsAsync(
                request.RoleId,
                cancellationToken);

        if (!roleExists)
        {
            throw new ValidationException(
                "Selected role does not exist.");
        }

        // Step 4: Check duplicate role.
        var alreadyAssigned =
            await _roleAssignmentRepository
                .HasActiveRoleAsync(
                    request.UserId,
                    request.RoleId,
                    cancellationToken);

        if (alreadyAssigned)
        {
            throw new ValidationException(
                "This role is already assigned to the account.");
        }

        // Step 5: Create assignment.
        var assignment = new UserRoleAssignment
        {
            UserId = request.UserId,
            RoleId = request.RoleId,
            AssignedAt = DateTime.UtcNow,
            Status = "Active"
        };

        // Step 6: Add assignment.
        await _roleAssignmentRepository.AddAsync(
            assignment,
            cancellationToken);

        // Step 7: Save through UnitOfWork.
        await _unitOfWork.SaveChangesAsync(
            cancellationToken);
    }

    // ==========================================
    // 5. Get Active Roles By User
    // ==========================================

    public async Task<IReadOnlyList<AssignedUserRoleDto>>
        GetActiveRolesByUserIdAsync(
            int userId,
            CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
        {
            return Array.Empty<AssignedUserRoleDto>();
        }

        // Step 1: Get active role assignments.
        var assignments = await _roleAssignmentRepository
            .GetActiveAssignmentsByUserIdAsync(
                userId,
                cancellationToken);

        if (assignments.Count == 0)
        {
            return Array.Empty<AssignedUserRoleDto>();
        }

        // Step 2: Get role information.
        var roles = await _roleAssignmentRepository
            .GetAllRolesAsync(cancellationToken);

        var roleLookup = roles.ToDictionary(
            role => role.RoleId);

        // Step 3: Map assignments to DTOs.
        var result = new List<AssignedUserRoleDto>();

        foreach (var assignment in assignments)
        {
            if (!roleLookup.TryGetValue(
                assignment.RoleId,
                out var role))
            {
                continue;
            }

            result.Add(new AssignedUserRoleDto
            {
                AssignmentId = assignment.AssignmentId,
                RoleId = assignment.RoleId,
                RoleName = role.RoleName,
                AssignedAt = assignment.AssignedAt,
                Status = assignment.Status
            });
        }

        // Step 4: Return sorted roles.
        return result
            .OrderBy(item => item.RoleName)
            .ThenBy(item => item.RoleId)
            .ToList();
    }
}
