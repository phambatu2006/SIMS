namespace SIMS.Application.Contracts.Grades;

public sealed record GradeSheetCreationCandidate(
    int SectionId,
    string SectionCode,
    int CourseId,
    int ActiveEnrollmentCount,
    int ComponentCount,
    decimal TotalWeight);
