namespace SIMS.Application.Contracts.Schedules;

public sealed class ClassScheduleDto
{
    public int ScheduleId { get; set; }
    public int SectionId { get; set; }
    public byte DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string Room { get; set; } = string.Empty;
}
