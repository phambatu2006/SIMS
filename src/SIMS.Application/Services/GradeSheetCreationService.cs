using System.ComponentModel.DataAnnotations;
using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Application.Services;

/// <summary>
/// Explicit, permission-protected creation of a Draft grade sheet.
/// The repository performs all data validation again within one transaction.
/// Existing grade sheets and entries are never changed by this service.
/// </summary>
public sealed class GradeSheetCreationService
{
    private readonly IGradeSheetCreationRepository _repository;
    private readonly IGradeAuthorizationContextProvider _authorization;

    public GradeSheetCreationService(
        IGradeSheetCreationRepository repository,
        IGradeAuthorizationContextProvider authorization)
    {

        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
    }

    private async Task EnsureAllowedAsync(CancellationToken cancellationToken)
    {
        var context = await _authorization.GetCurrentAsync(cancellationToken);
        if (context == null || !context.HasValidIdentity() ||
            !context.HasPermission(CoursePermissions.Manage) ||
            !(context.HasRole("Administrator") || context.HasRole("AcademicStaff")))
        {
            throw new UnauthorizedAccessException(
                "Creating grade sheets requires an active Administrator or AcademicStaff role and courses.manage.");
        }
    }

    public async Task<IReadOnlyList<GradeSheetCreationCandidate>> GetCandidatesAsync(
        CancellationToken cancellationToken = default)
    {
        await EnsureAllowedAsync(cancellationToken);
        return await _repository.GetCandidatesAsync(cancellationToken);
    }

    public async Task<GradeSheetCreationResult> CreateAsync(
        int sectionId,
        CancellationToken cancellationToken = default)
    {
        await EnsureAllowedAsync(cancellationToken);
        if (sectionId <= 0)
            throw new ValidationException("Select a valid course section.");
        return await _repository.CreateAsync(sectionId, cancellationToken);
    }
}
