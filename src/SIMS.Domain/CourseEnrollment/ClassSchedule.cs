
namespace SIMS.Domain.CourseEnrollment;

public class ClassSchedule
{
    public int ScheduleId { get; set; }

    public int SectionId { get; set; }

    public byte DayOfWeek { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }

    public string Room { get; set; } = string.Empty;
}
