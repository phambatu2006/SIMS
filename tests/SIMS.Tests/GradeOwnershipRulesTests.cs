
using SIMS.Application.Authorization;
using Xunit;

namespace SIMS.Tests;

public sealed class GradeOwnershipRulesTests
{
    // ==========================================
    // 1. LECTURER OWNERSHIP
    // ==========================================

    [Fact]
    public void AssignedLecturer_ReturnsTrue()
    {
        Assert.True(
            GradeOwnershipRules.IsAssignedLecturer(
                5, 5));
    }

    [Fact]
    public void DifferentLecturer_ReturnsFalse()
    {
        Assert.False(
            GradeOwnershipRules.IsAssignedLecturer(
                5, 6));
    }

    [Theory]
    [InlineData(null, 5)]
    [InlineData(5, null)]
    [InlineData(null, null)]
    [InlineData(0, 5)]
    [InlineData(-1, 5)]
    [InlineData(5, 0)]
    public void InvalidLecturerIds_ReturnFalse(
        int? actorId,
        int? assignedId)
    {
        Assert.False(
            GradeOwnershipRules.IsAssignedLecturer(
                actorId, assignedId));
    }

    // ==========================================
    // 2. LECTURER SECTION ACCESS
    // ==========================================

    [Theory]
    [InlineData(GradePermissions.View)]
    [InlineData(GradePermissions.Enter)]
    [InlineData(GradePermissions.Submit)]
    public void AssignedLecturer_CanAccessSection(
        string permission)
    {
        Assert.True(
            GradeOwnershipRules.CanAccessSection(
                "Lecturer",
                permission,
                10,
                10));
    }

    [Theory]
    [InlineData(GradePermissions.View)]
    [InlineData(GradePermissions.Enter)]
    [InlineData(GradePermissions.Submit)]
    public void OtherLecturer_CannotAccessSection(
        string permission)
    {
        Assert.False(
            GradeOwnershipRules.CanAccessSection(
                "Lecturer",
                permission,
                10,
                20));
    }

    [Theory]
    [InlineData(GradePermissions.Review)]
    [InlineData(GradePermissions.Publish)]
    public void Lecturer_CannotReviewOrPublish(
        string permission)
    {
        Assert.False(
            GradeOwnershipRules.CanAccessSection(
                "Lecturer",
                permission,
                10,
                10));
    }

    // ==========================================
    // 3. ADMIN SECTION ACCESS
    // ==========================================

    [Theory]
    [InlineData(GradePermissions.View)]
    [InlineData(GradePermissions.Enter)]
    [InlineData(GradePermissions.Submit)]
    public void Admin_CanAccessSection(
        string permission)
    {
        Assert.True(
            GradeOwnershipRules.CanAccessSection(
                "Administrator",
                permission,
                null,
                10));
    }

    [Theory]
    [InlineData(GradePermissions.Review)]
    [InlineData(GradePermissions.Publish)]
    public void AdminReviewAndPublish_AreNotSectionAccess(
        string permission)
    {
        Assert.False(
            GradeOwnershipRules.CanAccessSection(
                "Administrator",
                permission,
                null,
                10));
    }

    // ==========================================
    // 4. STUDENT SECTION ACCESS
    // ==========================================

    [Theory]
    [InlineData(GradePermissions.View)]
    [InlineData(GradePermissions.Enter)]
    [InlineData(GradePermissions.Submit)]
    public void Student_CannotUseSectionAccess(
        string permission)
    {
        Assert.False(
            GradeOwnershipRules.CanAccessSection(
                "Student",
                permission,
                null,
                10));
    }

    // ==========================================
    // 5. STUDENT OWNERSHIP
    // ==========================================

    [Fact]
    public void OwnStudentRecord_ReturnsTrue()
    {
        Assert.True(
            GradeOwnershipRules.IsOwnStudentRecord(
                100,
                100));
    }

    [Fact]
    public void OtherStudentRecord_ReturnsFalse()
    {
        Assert.False(
            GradeOwnershipRules.IsOwnStudentRecord(
                100,
                101));
    }

    [Theory]
    [InlineData(null, 100)]
    [InlineData(100, null)]
    [InlineData(0, 100)]
    [InlineData(-1, 100)]
    [InlineData(100, 0)]
    public void InvalidStudentIds_ReturnFalse(
        int? actorId,
        int? gradeStudentId)
    {
        Assert.False(
            GradeOwnershipRules.IsOwnStudentRecord(
                actorId,
                gradeStudentId));
    }

    // ==========================================
    // 6. STUDENT PUBLISHED GRADE ACCESS
    // ==========================================

    [Fact]
    public void Student_CanViewOwnPublishedGrade()
    {
        Assert.True(
            GradeOwnershipRules
                .CanViewOwnPublishedGrade(
                    "Student",
                    GradePermissions.View,
                    100,
                    100,
                    "Published"));
    }

    [Fact]
    public void Student_CannotViewOtherStudentGrade()
    {
        Assert.False(
            GradeOwnershipRules
                .CanViewOwnPublishedGrade(
                    "Student",
                    GradePermissions.View,
                    100,
                    101,
                    "Published"));
    }

    [Theory]
    [InlineData("Draft")]
    [InlineData("Submitted")]
    [InlineData("Returned")]
    [InlineData("Approved")]
    [InlineData(null)]
    public void Student_CannotViewUnpublishedGrade(
        string? status)
    {
        Assert.False(
            GradeOwnershipRules
                .CanViewOwnPublishedGrade(
                    "Student",
                    GradePermissions.View,
                    100,
                    100,
                    status));
    }

    [Fact]
    public void Student_CannotUseEnterPermissionToView()
    {
        Assert.False(
            GradeOwnershipRules
                .CanViewOwnPublishedGrade(
                    "Student",
                    GradePermissions.Enter,
                    100,
                    100,
                    "Published"));
    }

    [Fact]
    public void Lecturer_CannotUseStudentViewRule()
    {
        Assert.False(
            GradeOwnershipRules
                .CanViewOwnPublishedGrade(
                    "Lecturer",
                    GradePermissions.View,
                    100,
                    100,
                    "Published"));
    }

    // ==========================================
    // 7. UNKNOWN ROLE
    // ==========================================

    [Fact]
    public void UnknownRole_CannotAccessSection()
    {
        Assert.False(
            GradeOwnershipRules.CanAccessSection(
                "Guest",
                GradePermissions.View,
                10,
                10));
    }

    [Fact]
    public void NullRole_CannotViewStudentGrade()
    {
        Assert.False(
            GradeOwnershipRules
                .CanViewOwnPublishedGrade(
                    null,
                    GradePermissions.View,
                    100,
                    100,
                    "Published"));
    }
}
