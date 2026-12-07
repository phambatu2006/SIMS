
using SIMS.Application.Contracts.Enrollments;

namespace SIMS.Application.Interfaces.Services;

public interface IEnrollmentService
{
    Task<IReadOnlyList<EnrollmentDto>> GetAllAsync(
        CancellationToken cancellationToken = default);
    Task<EnrollmentDto?> GetByIdAsync(
        long enrollmentId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EnrollmentDto>> SearchAsync(
        int? studentId,
        int? sectionId,
        string? status,
        CancellationToken cancellationToken = default);
    Task<EnrollmentDto> CreateAsync(
        CreateEnrollmentRequest request,
        CancellationToken cancellationToken = default);
    Task<bool> UpdateStatusAsync(
        UpdateEnrollmentStatusRequest request,
        CancellationToken cancellationToken = default);
}
