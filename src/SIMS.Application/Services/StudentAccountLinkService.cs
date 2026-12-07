
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.Accounts;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;

namespace SIMS.Application.Services;

public sealed class StudentAccountLinkService
{
    private readonly IUserAccountStatusRepository
        _accountStatusRepository;

    private readonly IStudentAccountLinkRepository
        _linkRepository;

    private readonly IUnitOfWork _unitOfWork;

    public StudentAccountLinkService(
        IUserAccountStatusRepository accountStatusRepository,
        IStudentAccountLinkRepository linkRepository,
        IUnitOfWork unitOfWork)
    {
        _accountStatusRepository =
            accountStatusRepository ??
            throw new ArgumentNullException(
                nameof(accountStatusRepository));

        _linkRepository =
            linkRepository ??
            throw new ArgumentNullException(
                nameof(linkRepository));

        _unitOfWork = unitOfWork ??
            throw new ArgumentNullException(nameof(unitOfWork));
    }

    public Task<IReadOnlyList<AvailableStudentProfileDto>>
        GetAvailableStudentsAsync(
            CancellationToken cancellationToken = default)
    {
        return _linkRepository
            .GetAvailableStudentsAsync(cancellationToken);
    }

    public async Task LinkAsync(
        LinkStudentProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        Validator.ValidateObject(
            request,
            new ValidationContext(request),
            validateAllProperties: true);

        // 1. Get tracked account.
        var account = await _accountStatusRepository
            .GetTrackedByIdAsync(
                request.UserId,
                cancellationToken);

        if (account == null)
        {
            throw new ValidationException(
                "User account not found.");
        }

        // 2. Require an active account.
        if (account.Status != "Active" ||
            account.IsLocked)
        {
            throw new ValidationException(
                "The account must be active and unlocked.");
        }

        // 3. Prevent profile replacement.
        if (account.StudentId.HasValue)
        {
            throw new ValidationException(
                "This account already has a student profile.");
        }

        if (account.LecturerId.HasValue)
        {
            throw new ValidationException(
                "A lecturer account cannot be linked to a student.");
        }

        // 4. Require an active Student role.
        if (!await _linkRepository
            .HasActiveStudentRoleAsync(
                request.UserId,
                cancellationToken))
        {
            throw new ValidationException(
                "Assign an active Student role first.");
        }

        // 5. Verify selected student.
        if (!await _linkRepository
            .StudentExistsAsync(
                request.StudentId,
                cancellationToken))
        {
            throw new ValidationException(
                "Selected student does not exist.");
        }

        // 6. Reject duplicate profile ownership.
        if (await _linkRepository
            .StudentAlreadyLinkedAsync(
                request.StudentId,
                cancellationToken))
        {
            throw new ValidationException(
                "This student is already linked to another account.");
        }

        // 7. Update tracked entity.
        account.StudentId = request.StudentId;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
