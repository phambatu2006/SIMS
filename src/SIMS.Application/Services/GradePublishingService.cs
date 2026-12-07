
using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Application.Services;

/// <summary>
/// Publishes an approved grade sheet.
/// Uses the existing grade transaction,
/// repository, workflow and authorization rules.
/// </summary>
public sealed class GradePublishingService
{
    private readonly IGradeRepository _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IGradeTransaction _transaction;
    private readonly IGradeAuthorizationContextProvider
        _contextProvider;
    private readonly GradeOperationAuthorizationService
        _authorization;

    public GradePublishingService(
        IGradeRepository repository,
        IUnitOfWork unitOfWork,
        IGradeTransaction transaction,
        IGradeAuthorizationContextProvider contextProvider,
        GradeOperationAuthorizationService authorization)
    {
        _repository = repository
            ?? throw new ArgumentNullException(
                nameof(repository));

        _unitOfWork = unitOfWork
            ?? throw new ArgumentNullException(
                nameof(unitOfWork));

        _transaction = transaction
            ?? throw new ArgumentNullException(
                nameof(transaction));

        _contextProvider = contextProvider
            ?? throw new ArgumentNullException(
                nameof(contextProvider));

        _authorization = authorization
            ?? throw new ArgumentNullException(
                nameof(authorization));
    }

    public async Task<bool> PublishAsync(
        int gradeSheetId,
        byte[] expectedRowVersion,
        CancellationToken cancellationToken = default)
    {
        if (gradeSheetId <= 0)
        {
            throw new ValidationException(
                "Invalid GradeSheetId.");
        }

        if (expectedRowVersion == null ||
            expectedRowVersion.Length != 8)
        {
            throw new ValidationException(
                "Invalid RowVersion. Reload the grade sheet.");
        }

        return await _transaction.ExecuteAsync(
            gradeSheetId,
            async ct =>
            {
                // Resolve the authenticated user
                // from the trusted Web context.

                var context = await _contextProvider
                    .GetCurrentAsync(ct);

                if (context == null ||
                    !_authorization.CanPublishGradeSheet(
                        context,
                        gradeSheetId))
                {
                    throw new UnauthorizedAccessException(
                        "Only an authorized Admin " +
                        "can publish grade sheets.");
                }

                // Read the current database state
                // inside the grade transaction.

                var sheet = await _repository
                    .GetSheetByIdAsync(
                        gradeSheetId,
                        ct);

                if (sheet == null)
                {
                    return false;
                }

                // Reject stale forms.

                if (sheet.RowVersion == null ||
                    !sheet.RowVersion.SequenceEqual(
                        expectedRowVersion))
                {
                    throw new ValidationException(
                        "This grade sheet has changed. " +
                        "Reload before publishing.");
                }

                // Only Approved -> Published.

                GradeSheetWorkflow.ValidateTransition(
                    sheet.Status,
                    GradeSheetWorkflow.Published);

                if (!sheet.ApprovedAt.HasValue)
                {
                    throw new ValidationException(
                        "The grade sheet must have " +
                        "a valid approval record timestamp.");
                }

                // Confirm that the authenticated
                // user still exists.

                var userExists = await _repository
                    .UserAccountExistsAsync(
                        context.UserId,
                        ct);

                if (!userExists)
                {
                    throw new ValidationException(
                        "User account does not exist.");
                }

                // Apply the publishing transition.

                sheet.Status =
                    GradeSheetWorkflow.Published;

                sheet.PublishedAt = DateTime.UtcNow;

                _repository.UpdateSheet(sheet);

                await _unitOfWork.SaveChangesAsync(ct);

                return true;
            },
            cancellationToken);
    }
}
