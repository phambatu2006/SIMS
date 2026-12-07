
namespace SIMS.Application.Contracts.CourseSections;

public sealed class CourseSectionDto
{
    public int SectionId { get; set; }

    public string SectionCode { get; set; }
        = string.Empty;

    public int CourseId { get; set; }

    public int SemesterId { get; set; }

    public int LecturerId { get; set; }

    public int Capacity { get; set; }

    public string Status { get; set; }
        = string.Empty;
}
