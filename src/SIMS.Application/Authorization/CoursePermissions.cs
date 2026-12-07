
namespace SIMS.Application.Authorization;

public static class CoursePermissions
{
    // View course list and course details.
    public const string View = "courses.read";

    // Create new courses.
    public const string Create = "courses.manage";

    // Update existing courses.
    public const string Update = "courses.manage";

    // General course management.
    public const string Manage = "courses.manage";
}
