
namespace SIMS.Domain.CourseEnrollment;

public class Enrollment
{
    public long EnrollmentId { get; set; }

    public int StudentId { get; set; }

    public int SectionId { get; set; }

    public DateTime RegisteredAt { get; set; }

    public string RegistrationStatus { get; set; }
        = string.Empty;
}
