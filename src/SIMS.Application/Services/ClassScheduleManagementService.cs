using System.ComponentModel.DataAnnotations;
using SIMS.Application.Contracts.Schedules;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Application.Services;

public sealed class ClassScheduleManagementService : IClassScheduleManagementService
{
    private readonly IClassScheduleManagementRepository _repository;

    public ClassScheduleManagementService(IClassScheduleManagementRepository repository)
        => _repository = repository ?? throw new ArgumentNullException(nameof(repository));

    public Task<IReadOnlyList<ClassScheduleDto>> GetAllAsync(CancellationToken ct = default)
        => _repository.GetAllAsync(ct);

    public Task<ManageClassScheduleRequest?> GetForEditAsync(int id, CancellationToken ct = default)
        => _repository.GetForEditAsync(id, ct);

    public Task<int> CreateAsync(ManageClassScheduleRequest request, CancellationToken ct = default)
    {
        Validate(request);
        return _repository.CreateAsync(request, ct);
    }

    public Task<bool> UpdateAsync(ManageClassScheduleRequest request, CancellationToken ct = default)
    {
        if (request.ScheduleId <= 0) throw new ValidationException("Invalid schedule ID.");
        Validate(request);
        return _repository.UpdateAsync(request, ct);
    }

    public Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        if (id <= 0) throw new ValidationException("Invalid schedule ID.");
        return _repository.DeleteAsync(id, ct);
    }

    private static void Validate(ManageClassScheduleRequest request)
    {
        if (request is null) throw new ValidationException("Schedule is required.");
        Validator.ValidateObject(request, new ValidationContext(request), validateAllProperties: true);
        if (request.EndTime <= request.StartTime)
            throw new ValidationException("End time must be later than start time.");
        if (string.IsNullOrWhiteSpace(request.Room))
            throw new ValidationException("Room is required.");
    }
}
