
namespace SIMS.Application.Contracts.Enrollments;

public sealed class EnrollmentDto
{
    // ==========================================
    // Enrollment Primary Key
    // SQL: bigint
    // ==========================================

    public long EnrollmentId { get; set; }

    // ==========================================
    // Student Foreign Key
    // ==========================================

    public int StudentId { get; set; }

    // ==========================================
    // CourseSection Foreign Key
    // ==========================================

    public int SectionId { get; set; }

    // ==========================================
    // Registration Date and Time
    // ==========================================

    public DateTime RegisteredAt { get; set; }

    // ==========================================
    // Registration Status
    // SQL: varchar(24)
    // ==========================================

    public string RegistrationStatus { get; set; }
        = string.Empty;
}
