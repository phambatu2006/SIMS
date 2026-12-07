namespace SIMS.Application.Reporting;

public sealed record AcademicReportRow(
    string Name,
    string? Faculty,
    int StudentCount,
    int PublishedScoreCount,
    decimal? AverageScore);

public sealed record AcademicReport(
    AcademicReportRow Total,
    IReadOnlyList<AcademicReportRow> Faculties,
    IReadOnlyList<AcademicReportRow> Classes);

public interface IAcademicReportQuery
{
    Task<AcademicReport> GetAsync(CancellationToken cancellationToken = default);
}
