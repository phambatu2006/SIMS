
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.RegistrationPeriods;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Domain.CourseEnrollment;

namespace SIMS.Application.Services;

public sealed class RegistrationPeriodService
    : IRegistrationPeriodService
{
    // ==========================================
    // 1. Constants
    // ==========================================

    private const string Planned = "Planned";
    private const string Open = "Open";
    private const string Closed = "Closed";

    // ==========================================
    // 2. Dependencies
    // ==========================================

    private readonly IRegistrationPeriodRepository
        _repository;

    private readonly IUnitOfWork
        _unitOfWork;

    private readonly IRegistrationPeriodTransaction
        _transaction;

    // ==========================================
    // 3. Constructor for Existing Unit Tests
    // ==========================================

    // Backward compatibility with the 33 existing
    // fake-based unit tests.
    //
    // This constructor does NOT provide a SQL lock.
    // Production DI must use the 3-argument constructor.

    public RegistrationPeriodService(
        IRegistrationPeriodRepository repository,
        IUnitOfWork unitOfWork)
        : this(
            repository,
            unitOfWork,
            new InlineTestTransaction())
    {
    }

    // ==========================================
    // 4. Production Constructor
    // ==========================================

    public RegistrationPeriodService(
        IRegistrationPeriodRepository repository,
        IUnitOfWork unitOfWork,
        IRegistrationPeriodTransaction transaction)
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
    }

    // ==========================================
    // 5. Get All
    // ==========================================

    public async Task<IReadOnlyList<RegistrationPeriodDto>>
        GetAllAsync(
            CancellationToken cancellationToken = default)
    {
        var periods = await _repository.GetAllAsync(
            cancellationToken);

        return periods
            .Select(MapToDto)
            .ToList();
    }

    // ==========================================
    // 6. Get By ID
    // ==========================================

    public async Task<RegistrationPeriodDto?> GetByIdAsync(
        int registrationPeriodId,
        CancellationToken cancellationToken = default)
    {
        if (registrationPeriodId <= 0)
            return null;

        var period = await _repository.GetByIdAsync(
            registrationPeriodId,
            cancellationToken);

        return period == null
            ? null
            : MapToDto(period);
    }

    // ==========================================
    // 7. Search
    // ==========================================

    public async Task<IReadOnlyList<RegistrationPeriodDto>>
        SearchAsync(
            int? semesterId,
            string? status,
            string? keyword,
            CancellationToken cancellationToken = default)
    {
        if (semesterId.HasValue &&
            semesterId.Value <= 0)
        {
            throw new ValidationException(
                "Invalid semester ID.");
        }

        var normalizedStatus =
            string.IsNullOrWhiteSpace(status)
                ? null
                : status.Trim();

        var normalizedKeyword =
            string.IsNullOrWhiteSpace(keyword)
                ? null
                : keyword.Trim();

        if (normalizedStatus != null)
        {
            ValidateStatus(normalizedStatus);
        }

        var periods = await _repository.SearchAsync(
            semesterId,
            normalizedStatus,
            normalizedKeyword,
            cancellationToken);

        return periods
            .Select(MapToDto)
            .ToList();
    }

    // ==========================================
    // 8. Create With Semester Lock
    // ==========================================

    public async Task<RegistrationPeriodDto> CreateAsync(
        CreateRegistrationPeriodRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ValidateRequest(request);

        var periodName =
            ValidateAndNormalizePeriodName(
                request.PeriodName);

        return await _transaction.ExecuteAsync(
            request.SemesterId,
            async ct =>
            {
                // Validation must happen AFTER
                // acquiring the semester lock.

                await EnsureSemesterExistsAsync(
                    request.SemesterId,
                    ct);

                await EnsureNoOverlapAsync(
                    request.SemesterId,
                    request.StartAt,
                    request.EndAt,
                    null,
                    ct);

                var period = new RegistrationPeriod
                {
                    SemesterId = request.SemesterId,
                    PeriodName = periodName,
                    StartAt = request.StartAt,
                    EndAt = request.EndAt,
                    Status = Planned
                };

                await _repository.AddAsync(
                    period,
                    ct);

                await _unitOfWork.SaveChangesAsync(
                    ct);

                return MapToDto(period);
            },
            cancellationToken);
    }

    // ==========================================
    // 9. Update With Old + New Semester Locks
    // ==========================================

    public async Task<bool> UpdateAsync(
        UpdateRegistrationPeriodRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ValidateRequest(request);

        var periodName =
            ValidateAndNormalizePeriodName(
                request.PeriodName);

        // Pre-read only to discover the original
        // SemesterId. This is NOT authoritative.

        var initialPeriod = await _repository.GetByIdAsync(
            request.RegistrationPeriodId,
            cancellationToken);

        if (initialPeriod == null)
            return false;

        var originalSemesterId =
            initialPeriod.SemesterId;

        var semesterIds = new[]
        {
            originalSemesterId,
            request.SemesterId
        };

        return await _transaction.ExecuteAsync(
            semesterIds,
            async ct =>
            {
                // Re-read AFTER locking.
                // Repository must use AsNoTracking.

                var period =
                    await _repository.GetByIdAsync(
                        request.RegistrationPeriodId,
                        ct);

                if (period == null)
                    return false;

                // The period might have been moved
                // while this request was waiting.
                // Reject rather than write using
                // an outdated lock set.

                if (period.SemesterId !=
                    originalSemesterId)
                {
                    throw new ValidationException(
                        "Registration period changed " +
                        "semester during this operation. " +
                        "Please reload and try again.");
                }

                if (period.Status != Planned)
                {
                    throw new ValidationException(
                        "Only Planned registration " +
                        "periods can be edited.");
                }

                await EnsureSemesterExistsAsync(
                    request.SemesterId,
                    ct);

                await EnsureNoOverlapAsync(
                    request.SemesterId,
                    request.StartAt,
                    request.EndAt,
                    request.RegistrationPeriodId,
                    ct);

                period.SemesterId =
                    request.SemesterId;

                period.PeriodName =
                    periodName;

                period.StartAt =
                    request.StartAt;

                period.EndAt =
                    request.EndAt;

                _repository.Update(period);

                await _unitOfWork.SaveChangesAsync(
                    ct);

                return true;
            },
            cancellationToken);
    }

    // ==========================================
    // 10. Change Status With Semester Lock
    // ==========================================

    public async Task<bool> UpdateStatusAsync(
        UpdateRegistrationPeriodStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ValidateRequest(request);

        var newStatus =
            request.Status.Trim();

        ValidateStatus(newStatus);

        // Discover the semester before locking.

        var initialPeriod = await _repository.GetByIdAsync(
            request.RegistrationPeriodId,
            cancellationToken);

        if (initialPeriod == null)
            return false;

        var originalSemesterId =
            initialPeriod.SemesterId;

        return await _transaction.ExecuteAsync(
            originalSemesterId,
            async ct =>
            {
                // Re-read after obtaining the lock.

                var period =
                    await _repository.GetByIdAsync(
                        request.RegistrationPeriodId,
                        ct);

                if (period == null)
                    return false;

                if (period.SemesterId !=
                    originalSemesterId)
                {
                    throw new ValidationException(
                        "Registration period changed " +
                        "semester during this operation. " +
                        "Please reload and try again.");
                }

                var currentStatus =
                    period.Status;

                // No change, no database write.

                if (currentStatus == newStatus)
                    return true;

                // ==============================
                // Planned -> Open
                // ==============================

                if (currentStatus == Planned &&
                    newStatus == Open)
                {
                    var hasOtherOpen =
                        await _repository
                            .HasOtherOpenPeriodAsync(
                                period.SemesterId,
                                period.RegistrationPeriodId,
                                ct);

                    if (hasOtherOpen)
                    {
                        throw new ValidationException(
                            "Another registration period " +
                            "is already Open for this semester.");
                    }

                    var now = GetSchoolTime();

                    if (now < period.StartAt ||
                        now > period.EndAt)
                    {
                        throw new ValidationException(
                            "Registration period can only " +
                            "be opened within its configured " +
                            "start and end time.");
                    }

                    period.Status = Open;
                }

                // ==============================
                // Open -> Closed
                // ==============================

                else if (currentStatus == Open &&
                         newStatus == Closed)
                {
                    period.Status = Closed;
                }

                // ==============================
                // Invalid Transition
                // ==============================

                else
                {
                    throw new ValidationException(
                        "Invalid registration period " +
                        "status transition. " +
                        "Allowed workflow: " +
                        "Planned -> Open -> Closed.");
                }

                _repository.Update(period);

                await _unitOfWork.SaveChangesAsync(
                    ct);

                return true;
            },
            cancellationToken);
    }

    // ==========================================
    // 11. Validate DataAnnotations
    // ==========================================

    private static void ValidateRequest<T>(
        T request)
        where T : class
    {
        Validator.ValidateObject(
            request,
            new ValidationContext(request),
            validateAllProperties: true);
    }

    // ==========================================
    // 12. Validate Status
    // ==========================================

    private static void ValidateStatus(
        string status)
    {
        if (status != Planned &&
            status != Open &&
            status != Closed)
        {
            throw new ValidationException(
                "Status must be Planned, " +
                "Open or Closed.");
        }
    }

    // ==========================================
    // 13. Validate Period Name
    // ==========================================

    private static string
        ValidateAndNormalizePeriodName(
            string? periodName)
    {
        var normalized =
            periodName?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new ValidationException(
                "Period name is required.");
        }

        if (normalized.Length > 100)
        {
            throw new ValidationException(
                "Period name cannot exceed " +
                "100 characters.");
        }

        return normalized;
    }

    // ==========================================
    // 14. Ensure Semester Exists
    // ==========================================

    private async Task EnsureSemesterExistsAsync(
        int semesterId,
        CancellationToken cancellationToken)
    {
        var exists =
            await _repository.SemesterExistsAsync(
                semesterId,
                cancellationToken);

        if (!exists)
        {
            throw new ValidationException(
                "Semester does not exist.");
        }
    }

    // ==========================================
    // 15. Prevent Overlapping Periods
    // ==========================================

    private async Task EnsureNoOverlapAsync(
        int semesterId,
        DateTime startAt,
        DateTime endAt,
        int? excludedId,
        CancellationToken cancellationToken)
    {
        if (startAt == default ||
            endAt == default ||
            startAt >= endAt)
        {
            throw new ValidationException(
                "End date must be later " +
                "than start date.");
        }

        var overlaps =
            await _repository.HasOverlappingPeriodAsync(
                semesterId,
                startAt,
                endAt,
                excludedId,
                cancellationToken);

        if (overlaps)
        {
            throw new ValidationException(
                "Another registration period " +
                "overlaps this time range " +
                "in the same semester.");
        }
    }

    // ==========================================
    // 16. School Local Time
    // ==========================================

    private static DateTime GetSchoolTime()
    {
        // UTC+7, matching the existing
        // RegistrationPeriod convention.

        return DateTime.UtcNow.AddHours(7);
    }

    // ==========================================
    // 17. Entity -> DTO
    // ==========================================

    private static RegistrationPeriodDto MapToDto(
        RegistrationPeriod period)
    {
        return new RegistrationPeriodDto
        {
            RegistrationPeriodId =
                period.RegistrationPeriodId,

            SemesterId =
                period.SemesterId,

            PeriodName =
                period.PeriodName,

            StartAt =
                period.StartAt,

            EndAt =
                period.EndAt,

            Status =
                period.Status
        };
    }

    // ==========================================
    // 18. Compatibility for Existing Fake Tests
    // ==========================================

    private sealed class InlineTestTransaction
        : IRegistrationPeriodTransaction
    {
        public Task<T> ExecuteAsync<T>(
            int semesterId,
            Func<CancellationToken, Task<T>> action,
            CancellationToken cancellationToken = default)
        {
            return action(cancellationToken);
        }

        public Task<T> ExecuteAsync<T>(
            IReadOnlyCollection<int> semesterIds,
            Func<CancellationToken, Task<T>> action,
            CancellationToken cancellationToken = default)
        {
            return action(cancellationToken);
        }
    }
}
