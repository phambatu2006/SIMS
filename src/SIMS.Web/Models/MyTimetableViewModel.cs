namespace SIMS.Web.Models;

public sealed class MyTimetableViewModel
{
    public bool IsLinked { get; set; } = true;
    public string StudentName { get; set; } = string.Empty;
    public string StudentCode { get; set; } = string.Empty;
    public int EnrolledSectionCount { get; set; }
    public IReadOnlyList<MyTimetableMeetingRow> Meetings { get; set; }
        = Array.Empty<MyTimetableMeetingRow>();
}

public sealed class MyTimetableMeetingRow
{
    public int SectionId { get; set; }
    public string SectionCode { get; set; } = string.Empty;
    public string CourseCode { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    // 0 = Sunday, 1 = Monday, ..., 6 = Saturday (.NET convention).
    public byte DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string Room { get; set; } = string.Empty;
}
