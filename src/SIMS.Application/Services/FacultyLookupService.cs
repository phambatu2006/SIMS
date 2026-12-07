
using SIMS.Application.Contracts.Faculties;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Application.Services;

public sealed class FacultyLookupService
    : IFacultyLookupService
{
    private readonly IFacultyRepository _facultyRepository;

    public FacultyLookupService(
        IFacultyRepository facultyRepository)
    {
        _facultyRepository = facultyRepository
            ?? throw new ArgumentNullException(
                nameof(facultyRepository));
    }

    public async Task<IReadOnlyList<FacultyOptionDto>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var faculties = await _facultyRepository
            .GetAllAsync(cancellationToken);

        return faculties
            .Select(f => new FacultyOptionDto
            {
                FacultyId = f.FacultyId,
                FacultyName = f.FacultyName
            })
            .ToList();
    }
}
