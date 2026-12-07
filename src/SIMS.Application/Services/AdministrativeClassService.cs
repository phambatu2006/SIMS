
using SIMS.Application.Contracts.AdministrativeClasses;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Application.Services;

public sealed class AdministrativeClassService
    : IAdministrativeClassService
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly IAdministrativeClassRepository
        _administrativeClassRepository;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public AdministrativeClassService(
        IAdministrativeClassRepository administrativeClassRepository)
    {
        _administrativeClassRepository =
            administrativeClassRepository
            ?? throw new ArgumentNullException(
                nameof(administrativeClassRepository));
    }

    // ==========================================
    // 3. Get All Administrative Classes
    // ==========================================

    public async Task<IReadOnlyList<AdministrativeClassDto>>
        GetAllAsync(
            CancellationToken cancellationToken = default)
    {
        var classes = await _administrativeClassRepository
            .GetAllAsync(cancellationToken);

        return classes
            .Select(MapToDto)
            .ToList();
    }

    public Task<IReadOnlyList<AdministrativeClassDirectoryRow>> GetDirectoryAsync(
        CancellationToken cancellationToken = default)
    {
        return _administrativeClassRepository.GetDirectoryAsync(cancellationToken);
    }

    // ==========================================
    // 4. Get Administrative Class By ID
    // ==========================================

    public async Task<AdministrativeClassDto?> GetByIdAsync(
        int classId,
        CancellationToken cancellationToken = default)
    {
        if (classId <= 0)
        {
            return null;
        }

        var administrativeClass =
            await _administrativeClassRepository
                .GetByIdAsync(
                    classId,
                    cancellationToken);

        if (administrativeClass == null)
        {
            return null;
        }

        return MapToDto(administrativeClass);
    }

    // ==========================================
    // 5. Map Entity To DTO
    // ==========================================

    private static AdministrativeClassDto MapToDto(
        AdministrativeClass administrativeClass)
    {
        return new AdministrativeClassDto
        {
            ClassId = administrativeClass.ClassId,
            ClassName = administrativeClass.ClassName
        };
    }
}
