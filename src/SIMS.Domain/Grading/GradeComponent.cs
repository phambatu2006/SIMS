
namespace SIMS.Domain.Grading;

public class GradeComponent
{
    public int ComponentId { get; set; }

    public int CourseId { get; set; }

    public string ComponentName { get; set; } = string.Empty;

    public decimal Weight { get; set; }

    public bool IsRequired { get; set; }
}
