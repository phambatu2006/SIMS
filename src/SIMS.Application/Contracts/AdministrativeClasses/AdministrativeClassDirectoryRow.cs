namespace SIMS.Application.Contracts.AdministrativeClasses;

public sealed record AdministrativeClassDirectoryRow(
    int ClassId,
    string ClassName,
    string MajorName,
    string FacultyName,
    int StudentCount);
