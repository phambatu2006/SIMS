
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.Accounts;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;

namespace SIMS.Application.Services;

public sealed class LecturerAccountLinkService
{
    private readonly IUserAccountStatusRepository
        _accountRepository;

    private readonly ILecturerAccountLinkRepository
        _linkRepository;

    private readonly IUnitOfWork _unitOfWork;

    public LecturerAccountLinkService(
        IUserAccountStatusRepository accountRepository,
        ILecturerAccountLinkRepository linkRepository,
        IUnitOfWork unitOfWork)
    {
        _accountRepository = accountRepository
            ?? throw new ArgumentNullException(
                nameof(accountRepository));

        _linkRepository = linkRepository
            ?? throw new ArgumentNullException(
                nameof(linkRepository));

        _unitOfWork = unitOfWork
            ?? throw new ArgumentNullException(
                nameof(unitOfWork));
    }

    public Task<IReadOnlyList<AvailableLecturerProfileDto>>
        GetAvailableLecturersAsync(
            CancellationToken cancellationToken = default)
    {
        return _linkRepository
            .GetAvailableLecturersAsync(cancellationToken);
    }

    public async Task LinkAsync(
        LinkLecturerProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        Validator.ValidateObject(
            request,
            new ValidationContext(request),
            validateAllProperties: true);

        var account = await _accountRepository
            .GetTrackedByIdAsync(
                request.UserId,
                cancellationToken);

        if (account == null)
        {
            throw new ValidationException(
                "User account not found.");
        }

        if (account.Status != "Active" ||
            account.IsLocked)
        {
            throw new ValidationException(
                "The account must be active and unlocked.");
        }

        if (account.StudentId.HasValue)
        {
            throw new ValidationException(
                "This account is linked to a student profile.");
        }

        if (account.LecturerId.HasValue)
        {
            throw new ValidationException(
                "This account already has a lecturer profile.");
        }

        var hasLecturerRole = await _linkRepository
            .HasActiveLecturerRoleAsync(
                request.UserId,
                cancellationToken);

        if (!hasLecturerRole)
        {
            throw new ValidationException(
                "Assign an active Lecturer role first.");
        }

        if (!await _linkRepository
            .LecturerExistsAsync(
                request.LecturerId,
                cancellationToken))
        {
            throw new ValidationException(
                "The selected lecturer does not exist.");
        }

        if (await _linkRepository
            .LecturerAlreadyLinkedAsync(
                request.LecturerId,
                cancellationToken))
        {
            throw new ValidationException(
                "This lecturer is already linked to another account.");
        }

        account.LecturerId = request.LecturerId;

        await _unitOfWork.SaveChangesAsync(
            cancellationToken);
    }
}
