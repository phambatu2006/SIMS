
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.Accounts;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Application.Services;

public sealed class RoleRevocationService
    : IRoleRevocationService
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly IUserAccountRepository
        _userAccountRepository;

    private readonly IRoleRevocationRepository
        _revocationRepository;

    private readonly IRoleRevocationTransaction
        _transaction;

    private readonly IUnitOfWork
        _unitOfWork;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public RoleRevocationService(
        IUserAccountRepository userAccountRepository,
        IRoleRevocationRepository revocationRepository,
        IRoleRevocationTransaction transaction,
        IUnitOfWork unitOfWork)
    {
        _userAccountRepository = userAccountRepository
            ?? throw new ArgumentNullException(
                nameof(userAccountRepository));

        _revocationRepository = revocationRepository
            ?? throw new ArgumentNullException(
                nameof(revocationRepository));

        _transaction = transaction
            ?? throw new ArgumentNullException(
                nameof(transaction));

        _unitOfWork = unitOfWork
            ?? throw new ArgumentNullException(
                nameof(unitOfWork));
    }

    // ==========================================
    // 3. Revoke Role
    // ==========================================

    public async Task RevokeRoleAsync(
        RevokeUserRoleRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Step 1: Validate request.
        Validator.ValidateObject(
            request,
            new ValidationContext(request),
            validateAllProperties: true);

        // Step 2: Execute all checks and changes
        // inside the protected transaction.
        await _transaction.ExecuteAsync(
            async ct =>
            {
                // Step 3: Check account exists.
                var account = await _userAccountRepository
                    .GetByIdAsync(request.UserId, ct);

                if (account == null)
                {
                    throw new ValidationException(
                        "User account does not exist.");
                }

                // Step 4: Find active assignment.
                var assignment =
                    await _revocationRepository
                        .GetActiveAssignmentAsync(
                            request.AssignmentId,
                            request.UserId,
                            ct);

                if (assignment == null)
                {
                    throw new ValidationException(
                        "Active role assignment does not exist.");
                }

                // Step 5: Identify Administrator role.
                var administratorRoleId =
                    await _revocationRepository
                        .GetAdministratorRoleIdAsync(ct);

                if (!administratorRoleId.HasValue)
                {
                    throw new ValidationException(
                        "Administrator role configuration is missing.");
                }

                // Step 6: Protect the last Administrator.
                if (assignment.RoleId ==
                    administratorRoleId.Value)
                {
                    var administratorCount =
                        await _revocationRepository
                            .CountActiveAdministratorsAsync(ct);

                    if (administratorCount <= 1)
                    {
                        throw new ValidationException(
                            "Cannot revoke the last active " +
                            "Administrator role.");
                    }
                }

                // Step 7: Mark assignment inactive.
                _revocationRepository.MarkInactive(
                    assignment);

                // Step 8: Save through UnitOfWork.
                await _unitOfWork.SaveChangesAsync(ct);
            },
            cancellationToken);
    }
}
