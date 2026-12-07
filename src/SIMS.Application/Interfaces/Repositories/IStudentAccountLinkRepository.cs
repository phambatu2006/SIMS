
using SIMS.Application.Contracts.Accounts;

namespace SIMS.Application.Interfaces.Repositories;

public interface IStudentAccountLinkRepository
{
    Task<IReadOnlyList<AvailableStudentProfileDto>>
        GetAvailableStudentsAsync(
            CancellationToken cancellationToken = default);

    Task<bool> HasActiveStudentRoleAsync(
        int userId,
        CancellationToken cancellationToken = default);

    Task<bool> StudentExistsAsync(
        int studentId,
        CancellationToken cancellationToken = default);

    Task<bool> StudentAlreadyLinkedAsync(
        int studentId,
        CancellationToken cancellationToken = default);
}
