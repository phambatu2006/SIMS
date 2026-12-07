
namespace SIMS.Application.Interfaces.Services;

// ==========================================
// Shared lookup option
// ==========================================

public sealed record CourseSectionLookupItem(
    int Id,
    string DisplayName);

// ==========================================
// Course Section Lookup Service
// ==========================================

public interface ICourseSectionLookupService
{
    Task<IReadOnlyList<CourseSectionLookupItem>>
        GetCoursesAsync(
            CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CourseSectionLookupItem>>
        GetSemestersAsync(
            CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CourseSectionLookupItem>>
        GetLecturersAsync(
            CancellationToken cancellationToken = default);
}
