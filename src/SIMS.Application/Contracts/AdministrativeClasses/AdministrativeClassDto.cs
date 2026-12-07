
namespace SIMS.Application.Contracts.AdministrativeClasses;

public sealed class AdministrativeClassDto
{
    // ==========================================
    // 1. Administrative Class ID
    // ==========================================

    public int ClassId { get; set; }

    // ==========================================
    // 2. Administrative Class Name
    // ==========================================

    public string ClassName { get; set; } = string.Empty;
}
