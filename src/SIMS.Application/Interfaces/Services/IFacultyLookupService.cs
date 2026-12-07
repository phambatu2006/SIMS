
using SIMS.Application.Contracts.Faculties;

namespace SIMS.Application.Interfaces.Services;

public interface IFacultyLookupService
{
    Task<IReadOnlyList<FacultyOptionDto>> GetAllAsync(
        CancellationToken cancellationToken = default);
}
