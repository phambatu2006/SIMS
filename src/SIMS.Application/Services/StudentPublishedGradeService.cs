
using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Application.Services;

public sealed class StudentPublishedGradeService
{
    private readonly IStudentPublishedGradeRepository _repository;
    private readonly IGradeAuthorizationContextProvider _contextProvider;

    public StudentPublishedGradeService(
        IStudentPublishedGradeRepository repository,
        IGradeAuthorizationContextProvider contextProvider)
    {
        _repository = repository
            ?? throw new ArgumentNullException(nameof(repository));

        _contextProvider = contextProvider
            ?? throw new ArgumentNullException(nameof(contextProvider));
    }

    public async Task<IReadOnlyList<StudentPublishedGradeDto>>
        GetMyGradesAsync(
            CancellationToken cancellationToken = default)
    {
        var context = await _contextProvider
            .GetCurrentAsync(cancellationToken);

        if (context == null ||
            !context.HasValidIdentity() ||
            !context.HasRoleAndPermission(
                GradeRolePermissionRules.Student,
                GradePermissions.View))
        {
            throw new UnauthorizedAccessException(
                "You do not have permission to view student grades.");
        }

        return await _repository
            .GetPublishedGradesByUserIdAsync(
                context.UserId,
                cancellationToken);
    }
}
