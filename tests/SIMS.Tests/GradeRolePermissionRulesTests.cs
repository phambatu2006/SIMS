
using SIMS.Application.Authorization;
using Xunit;

namespace SIMS.Tests;

public sealed class GradeRolePermissionRulesTests
{
    // ==========================================
    // 1. VALID ROLES
    // ==========================================

    [Theory]
    [InlineData("Administrator")]
    [InlineData("Lecturer")]
    [InlineData("Student")]
    public void ValidRole_ReturnsTrue(string role)
    {
        Assert.True(
            GradeRolePermissionRules.IsValidRole(role));
    }

    // ==========================================
    // 2. INVALID ROLES
    // ==========================================

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Unknown")]
    [InlineData("Guest")]
    [InlineData("admin")]
    public void InvalidRole_ReturnsFalse(string? role)
    {
        Assert.False(
            GradeRolePermissionRules.IsValidRole(role));
    }

    // ==========================================
    // 3. ADMIN PERMISSIONS
    // ==========================================

    [Theory]
    [InlineData(GradePermissions.View)]
    [InlineData(GradePermissions.Enter)]
    [InlineData(GradePermissions.Submit)]
    [InlineData(GradePermissions.Review)]
    [InlineData(GradePermissions.Publish)]
    public void Admin_CanHaveGradePermissions(
        string permission)
    {
        Assert.True(
            GradeRolePermissionRules.CanHavePermission(
                "Administrator",
                permission));
    }

    // ==========================================
    // 4. LECTURER ALLOWED PERMISSIONS
    // ==========================================

    [Theory]
    [InlineData(GradePermissions.View)]
    [InlineData(GradePermissions.Enter)]
    [InlineData(GradePermissions.Submit)]
    public void Lecturer_CanHaveTeachingPermissions(
        string permission)
    {
        Assert.True(
            GradeRolePermissionRules.CanHavePermission(
                "Lecturer",
                permission));
    }

    // ==========================================
    // 5. LECTURER RESTRICTED PERMISSIONS
    // ==========================================

    [Theory]
    [InlineData(GradePermissions.Review)]
    [InlineData(GradePermissions.Publish)]
    public void Lecturer_CannotReviewOrPublish(
        string permission)
    {
        Assert.False(
            GradeRolePermissionRules.CanHavePermission(
                "Lecturer",
                permission));
    }

    // ==========================================
    // 6. STUDENT VIEW PERMISSION
    // ==========================================

    [Fact]
    public void Student_CanHaveViewPermission()
    {
        Assert.True(
            GradeRolePermissionRules.CanHavePermission(
                "Student",
                GradePermissions.View));
    }

    // ==========================================
    // 7. STUDENT RESTRICTED PERMISSIONS
    // ==========================================

    [Theory]
    [InlineData(GradePermissions.Enter)]
    [InlineData(GradePermissions.Submit)]
    [InlineData(GradePermissions.Review)]
    [InlineData(GradePermissions.Publish)]
    public void Student_CannotModifyGrades(
        string permission)
    {
        Assert.False(
            GradeRolePermissionRules.CanHavePermission(
                "Student",
                permission));
    }

    // ==========================================
    // 8. UNKNOWN PERMISSION
    // ==========================================

    [Fact]
    public void UnknownPermission_IsRejected()
    {
        Assert.False(
            GradeRolePermissionRules.CanHavePermission(
                "Administrator",
                "grades.delete.all"));
    }

    // ==========================================
    // 9. NULL PERMISSION
    // ==========================================

    [Fact]
    public void NullPermission_IsRejected()
    {
        Assert.False(
            GradeRolePermissionRules.CanHavePermission(
                "Administrator",
                null));
    }

    // ==========================================
    // 10. REVIEW RESTRICTION
    // ==========================================

    [Theory]
    [InlineData("Administrator", true)]
    [InlineData("Lecturer", false)]
    [InlineData("Student", false)]
    public void ReviewPermission_IsRestricted(
        string role,
        bool expected)
    {
        Assert.Equal(
            expected,
            GradeRolePermissionRules.CanReview(role));
    }

    // ==========================================
    // 11. PUBLISH RESTRICTION
    // ==========================================

    [Theory]
    [InlineData("Administrator", true)]
    [InlineData("Lecturer", false)]
    [InlineData("Student", false)]
    public void PublishPermission_IsRestricted(
        string role,
        bool expected)
    {
        Assert.Equal(
            expected,
            GradeRolePermissionRules.CanPublish(role));
    }

    // ==========================================
    // 12. GRADE ENTRY RESTRICTION
    // ==========================================

    [Theory]
    [InlineData("Administrator", true)]
    [InlineData("Lecturer", true)]
    [InlineData("Student", false)]
    public void EnterGradesPermission_IsRestricted(
        string role,
        bool expected)
    {
        Assert.Equal(
            expected,
            GradeRolePermissionRules.CanEnterGrades(role));
    }

    // ==========================================
    // 13. SUBMISSION RESTRICTION
    // ==========================================

    [Theory]
    [InlineData("Administrator", true)]
    [InlineData("Lecturer", true)]
    [InlineData("Student", false)]
    public void SubmitPermission_IsRestricted(
        string role,
        bool expected)
    {
        Assert.Equal(
            expected,
            GradeRolePermissionRules.CanSubmit(role));
    }
}
