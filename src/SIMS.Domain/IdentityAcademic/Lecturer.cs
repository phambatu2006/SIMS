
namespace SIMS.Domain.IdentityAcademic;

public class Lecturer
{
    public int LecturerId { get; set; }

    public string LecturerCode { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public int FacultyId { get; set; }
}
