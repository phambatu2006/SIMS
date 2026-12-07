
using System;
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Students;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Application.Services;

public sealed class StudentProfileService
{
    private readonly IUserAccountRepository
        _userAccountRepository;

    private readonly IStudentService
        _studentService;

    private readonly IGradeAuthorizationContextProvider
        _contextProvider;

    public StudentProfileService(
        IUserAccountRepository userAccountRepository,
        IStudentService studentService,
        IGradeAuthorizationContextProvider contextProvider)
    {
        _userAccountRepository = userAccountRepository
            ?? throw new ArgumentNullException(
                nameof(userAccountRepository));

        _studentService = studentService
            ?? throw new ArgumentNullException(
                nameof(studentService));

        _contextProvider = contextProvider
            ?? throw new ArgumentNullException(
                nameof(contextProvider));
    }

    // ==========================================
    // GET CURRENT STUDENT PROFILE
    // ==========================================

    public async Task<StudentDto?> GetMyProfileAsync(
        CancellationToken cancellationToken = default)
    {
        // 1. Get authenticated user context.

        var context = await _contextProvider
            .GetCurrentAsync(cancellationToken);

        // 2. Require a valid Student identity
        //    with grade viewing permission.

        if (context == null ||
            !context.HasValidIdentity() ||
            !context.HasRoleAndPermission(
                GradeRolePermissionRules.Student,
                GradePermissions.View))
        {
            throw new UnauthorizedAccessException(
                "Only an authorized Student can view this profile.");
        }

        // 3. Find the currently logged-in account.
        //    Never take UserId from route or form.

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
                "The student account is not active.");
        }

        // 4. Check linked StudentId.

        if (!account.StudentId.HasValue ||
            account.StudentId.Value <= 0)
        {
            return null;
        }

        // 5. Read the linked student through
        //    the existing Application Service.

        return await _studentService
            .GetByIdAsync(
                account.StudentId.Value,
                cancellationToken);
    }
}
