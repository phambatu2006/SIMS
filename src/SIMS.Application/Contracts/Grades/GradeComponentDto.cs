
namespace SIMS.Application.Contracts.Grades;

public sealed class GradeComponentDto
{
    public int ComponentId { get; set; }

    public int CourseId { get; set; }

    public string ComponentName { get; set; } =
        string.Empty;

    public decimal Weight { get; set; }

    public bool IsRequired { get; set; }
}
