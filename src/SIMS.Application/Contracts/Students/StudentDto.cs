
namespace SIMS.Application.Contracts.Students;

public sealed class StudentDto
{
    // ==========================================
    // 1. Student Identification
    // ==========================================

    public int StudentId { get; set; }

    public string StudentCode { get; set; } = string.Empty;

    // ==========================================
    // 2. Personal Information
    // ==========================================

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? Phone { get; set; }

    // ==========================================
    // 3. Academic Information
    // ==========================================

    public int ClassId { get; set; }

    public string Status { get; set; } = string.Empty;
}
