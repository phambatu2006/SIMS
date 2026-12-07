
namespace SIMS.Domain.IdentityAcademic;

public class Student
{
    public int StudentId { get; set; }

    public string StudentCode { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? Phone { get; set; }

    public string Status { get; set; } = string.Empty;

    public int ClassId { get; set; }
}
