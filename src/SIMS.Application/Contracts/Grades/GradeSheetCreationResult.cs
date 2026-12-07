namespace SIMS.Application.Contracts.Grades;

public sealed record GradeSheetCreationResult(
    int GradeSheetId,
    int SectionId,
    int CreatedEntryCount);
