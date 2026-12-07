using SIMS.Application.Contracts.Lecturers;

namespace SIMS.Web.Models;

public sealed record TeachingScheduleViewModel(
    LecturerDto? Lecturer,
    int AssignedSectionCount,
    IReadOnlyList<MyTimetableMeetingRow> Meetings);

public sealed record NextTeachingClassViewModel(
    bool IsLinked,
    MyTimetableMeetingRow? Meeting,
    DateTimeOffset? StartsAt);
