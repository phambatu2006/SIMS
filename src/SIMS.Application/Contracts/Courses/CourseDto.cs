
namespace SIMS.Application.Contracts.Courses;

public sealed class CourseDto
{
    public int CourseId { get; set; }

    public string CourseCode { get; set; }
        = string.Empty;

    public string CourseName { get; set; }
        = string.Empty;

    public int Credits { get; set; }
}
