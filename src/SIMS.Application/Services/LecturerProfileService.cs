
using System;
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Contracts.Lecturers;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Application.Services;

public sealed class LecturerProfileService
{
    private readonly IUserAccountRepository
        _userAccountRepository;

    private readonly ILecturerService
        _lecturerService;

    private readonly IGradeAuthorizationContextProvider
        _authorizationContextProvider;

    public LecturerProfileService(
        IUserAccountRepository userAccountRepository,
        ILecturerService lecturerService,
        IGradeAuthorizationContextProvider authorizationContextProvider)
    {
        _userAccountRepository =
            userAccountRepository
            ?? throw new ArgumentNullException(
                nameof(userAccountRepository));

        _lecturerService =
            lecturerService
            ?? throw new ArgumentNullException(
                nameof(lecturerService));

        _authorizationContextProvider =
            authorizationContextProvider
            ?? throw new ArgumentNullException(
                nameof(authorizationContextProvider));
    }

    public async Task<LecturerDto?> GetMyProfileAsync(
        CancellationToken cancellationToken = default)
    {
        // Get authenticated identity and active roles.
        var context = await _authorizationContextProvider
            .GetCurrentAsync(cancellationToken);

        // Require an authenticated Lecturer.
        if (context == null ||
            !context.HasValidIdentity() ||
            !context.HasRole("Lecturer"))
        {
            throw new UnauthorizedAccessException(
                "Only an active Lecturer can view this profile.");
        }

        // Never accept UserId or LecturerId
        // from the browser.
        var account = await _userAccountRepository
            .GetByIdAsync(
                context.UserId,
                cancellationToken);

        if (account == null ||
            !string.Equals(
                account.Status,
                "Active",
                StringComparison.OrdinalIgnoreCase) ||
            account.IsLocked)
        {
            throw new UnauthorizedAccessException(
                "The lecturer account is not active.");
        }

        // Account has no linked lecturer profile.
        if (!account.LecturerId.HasValue ||
            account.LecturerId.Value <= 0)
        {
            return null;
        }

        // Only read the lecturer linked to
        // the current authenticated account.
        return await _lecturerService.GetByIdAsync(
            account.LecturerId.Value,
            cancellationToken);
    }
}
