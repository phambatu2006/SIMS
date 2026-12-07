
using SIMS.Application.Authorization;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeAccessPolicyTests
{
    // ==========================================
    // 1. ADMIN SECTION ACCESS
    // ==========================================

    [Theory]
    [InlineData(GradePermissions.View)]
    [InlineData(GradePermissions.Enter)]
    [InlineData(GradePermissions.Submit)]
    public void Admin_WithPermission_CanAccessSection(
        string permission)
    {
        var result = GradeAccessPolicy.CanAccessSection(
            "Administrator",
            permission,
            isAuthenticated: true,
            hasPermissionClaim: true,
            isAssignedLecturer: false);

        Assert.True(result);
    }

    // ==========================================
    // 2. ADMIN WITHOUT PERMISSION
    // ==========================================

    [Fact]
    public void Admin_WithoutClaim_IsRejected()
    {
        Assert.False(
            GradeAccessPolicy.CanAccessSection(
                "Administrator",
                GradePermissions.Enter,
                true,
                false,
                false));
    }

    // ==========================================
    // 3. ANONYMOUS ADMIN
    // ==========================================

    [Fact]
    public void UnauthenticatedAdmin_IsRejected()
    {
        Assert.False(
            GradeAccessPolicy.CanAccessSection(
                "Administrator",
                GradePermissions.Enter,
                false,
                true,
                false));
    }

    // ==========================================
    // 4. ASSIGNED LECTURER
    // ==========================================

    [Theory]
    [InlineData(GradePermissions.View)]
    [InlineData(GradePermissions.Enter)]
    [InlineData(GradePermissions.Submit)]
    public void AssignedLecturer_CanAccessSection(
        string permission)
    {
        Assert.True(
            GradeAccessPolicy.CanAccessSection(
                "Lecturer",
                permission,
                true,
                true,
                true));
    }

    // ==========================================
    // 5. OTHER LECTURER
    // ==========================================

    [Theory]
    [InlineData(GradePermissions.View)]
    [InlineData(GradePermissions.Enter)]
    [InlineData(GradePermissions.Submit)]
    public void OtherLecturer_IsRejected(
        string permission)
    {
        Assert.False(
            GradeAccessPolicy.CanAccessSection(
                "Lecturer",
                permission,
                true,
                true,
                false));
    }

    // ==========================================
    // 6. LECTURER WITHOUT CLAIM
    // ==========================================

    [Fact]
    public void Lecturer_WithoutClaim_IsRejected()
    {
        Assert.False(
            GradeAccessPolicy.CanAccessSection(
                "Lecturer",
                GradePermissions.Enter,
                true,
                false,
                true));
    }

    // ==========================================
    // 7. STUDENT SECTION ACCESS
    // ==========================================

    [Fact]
    public void Student_CannotAccessEntireSection()
    {
        Assert.False(
            GradeAccessPolicy.CanAccessSection(
                "Student",
                GradePermissions.View,
                true,
                true,
                false));
    }

    // ==========================================
    // 8. REVIEW PERMISSION
    // ==========================================

    [Fact]
    public void Admin_WithClaim_CanReview()
    {
        Assert.True(
            GradeAccessPolicy.CanReviewGradeSheet(
                "Administrator",
                true,
                true));
    }

    [Theory]
    [InlineData("Lecturer")]
    [InlineData("Student")]
    [InlineData("Guest")]
    public void NonAdmin_CannotReview(
        string role)
    {
        Assert.False(
            GradeAccessPolicy.CanReviewGradeSheet(
                role,
                true,
                true));
    }

    [Fact]
    public void Admin_WithoutReviewClaim_IsRejected()
    {
        Assert.False(
            GradeAccessPolicy.CanReviewGradeSheet(
                "Administrator",
                true,
                false));
    }

    // ==========================================
    // 9. PUBLISH PERMISSION
    // ==========================================

    [Fact]
    public void Admin_WithClaim_CanPublish()
    {
        Assert.True(
            GradeAccessPolicy.CanPublishGradeSheet(
                "Administrator",
                true,
                true));
    }

    [Theory]
    [InlineData("Lecturer")]
    [InlineData("Student")]
    public void NonAdmin_CannotPublish(
        string role)
    {
        Assert.False(
            GradeAccessPolicy.CanPublishGradeSheet(
                role,
                true,
                true));
    }

    [Fact]
    public void Admin_WithoutPublishClaim_IsRejected()
    {
        Assert.False(
            GradeAccessPolicy.CanPublishGradeSheet(
                "Administrator",
                true,
                false));
    }

    // ==========================================
    // 10. STUDENT ACCESS
    // ==========================================

    [Fact]
    public void Student_CanViewOwnPublishedGrade()
    {
        Assert.True(
            GradeAccessPolicy.CanViewStudentGrade(
                "Student",
                true,
                true,
                true));
    }

    [Fact]
    public void Student_CannotViewOtherGrade()
    {
        Assert.False(
            GradeAccessPolicy.CanViewStudentGrade(
                "Student",
                true,
                true,
                false));
    }

    [Fact]
    public void Student_WithoutViewClaim_IsRejected()
    {
        Assert.False(
            GradeAccessPolicy.CanViewStudentGrade(
                "Student",
                true,
                false,
                true));
    }

    [Fact]
    public void AnonymousStudent_IsRejected()
    {
        Assert.False(
            GradeAccessPolicy.CanViewStudentGrade(
                "Student",
                false,
                true,
                true));
    }

    [Fact]
    public void Lecturer_CannotUseStudentGradeAccess()
    {
        Assert.False(
            GradeAccessPolicy.CanViewStudentGrade(
                "Lecturer",
                true,
                true,
                true));
    }

    // ==========================================
    // 11. INVALID PERMISSION
    // ==========================================

    [Fact]
    public void UnknownPermission_IsRejected()
    {
        Assert.False(
            GradeAccessPolicy.CanAccessSection(
                "Administrator",
                "grades.unknown",
                true,
                true,
                false));
    }

    [Fact]
    public void NullRole_IsRejected()
    {
        Assert.False(
            GradeAccessPolicy.CanAccessSection(
                null,
                GradePermissions.Enter,
                true,
                true,
                true));
    }
}
