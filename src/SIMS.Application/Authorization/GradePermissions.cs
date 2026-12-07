
namespace SIMS.Application.Authorization;

public static class GradePermissions
{
    // ==========================================
    // 1. VIEW GRADE MANAGEMENT
    // ==========================================

    public const string View =
        "grades.view";

    // ==========================================
    // 2. ENTER AND UPDATE SCORES
    // ==========================================

    public const string Enter =
        "grades.enter";

    // ==========================================
    // 3. SUBMIT GRADE SHEETS
    // ==========================================

    public const string Submit =
        "grades.submit";

    // ==========================================
    // 4. APPROVE OR RETURN GRADE SHEETS
    // ==========================================

    public const string Review =
        "grades.review";

    // ==========================================
    // 5. PUBLISH GRADE SHEETS
    // ==========================================

    public const string Publish =
        "grades.publish";

    // ==========================================
    // 6. ALL GRADE PERMISSIONS
    // ==========================================

    public static IReadOnlyList<string> All { get; } =
        Array.AsReadOnly(new[]
        {
            View,
            Enter,
            Submit,
            Review,
            Publish
        });
}
