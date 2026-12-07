
using SIMS.Application.Contracts.Accounts;

namespace SIMS.Application.Interfaces.Repositories;

public interface ILecturerAccountLinkRepository
{
    Task<IReadOnlyList<AvailableLecturerProfileDto>>
        GetAvailableLecturersAsync(
            CancellationToken cancellationToken = default);

    Task<bool> HasActiveLecturerRoleAsync(
        int userId,
        CancellationToken cancellationToken = default);

    Task<bool> LecturerExistsAsync(
        int lecturerId,
        CancellationToken cancellationToken = default);

    Task<bool> LecturerAlreadyLinkedAsync(
        int lecturerId,
        CancellationToken cancellationToken = default);
}
