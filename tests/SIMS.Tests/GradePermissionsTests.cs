
using System;
using System.Linq;

using SIMS.Application.Authorization;

using Xunit;

namespace SIMS.Tests;

public sealed class GradePermissionsTests
{
    // ==========================================
    // TC01: VIEW PERMISSION
    // ==========================================

    [Fact]
    public void ViewPermission_IsCorrect()
    {
        Assert.Equal(
            "grades.view",
            GradePermissions.View);
    }

    // ==========================================
    // TC02: ENTER PERMISSION
    // ==========================================

    [Fact]
    public void EnterPermission_IsCorrect()
    {
        Assert.Equal(
            "grades.enter",
            GradePermissions.Enter);
    }

    // ==========================================
    // TC03: SUBMIT PERMISSION
    // ==========================================

    [Fact]
    public void SubmitPermission_IsCorrect()
    {
        Assert.Equal(
            "grades.submit",
            GradePermissions.Submit);
    }

    // ==========================================
    // TC04: REVIEW PERMISSION
    // ==========================================

    [Fact]
    public void ReviewPermission_IsCorrect()
    {
        Assert.Equal(
            "grades.review",
            GradePermissions.Review);
    }

    // ==========================================
    // TC05: PUBLISH PERMISSION
    // ==========================================

    [Fact]
    public void PublishPermission_IsCorrect()
    {
        Assert.Equal(
            "grades.publish",
            GradePermissions.Publish);
    }

    // ==========================================
    // TC06: PERMISSIONS ARE UNIQUE
    // ==========================================

    [Fact]
    public void AllPermissions_AreUnique()
    {
        var permissions = GradePermissions.All;

        Assert.Equal(
            permissions.Count,
            permissions.Distinct(
                StringComparer.Ordinal).Count());
    }

    // ==========================================
    // TC07: ALL PERMISSIONS ARE PRESENT
    // ==========================================

    [Fact]
    public void AllPermissions_ContainsFiveEntries()
    {
        var permissions = GradePermissions.All;

        Assert.Equal(5, permissions.Count);

        Assert.Contains(
            GradePermissions.View,
            permissions);

        Assert.Contains(
            GradePermissions.Enter,
            permissions);

        Assert.Contains(
            GradePermissions.Submit,
            permissions);

        Assert.Contains(
            GradePermissions.Review,
            permissions);

        Assert.Contains(
            GradePermissions.Publish,
            permissions);
    }

    // ==========================================
    // TC08: PERMISSIONS ARE NOT EMPTY
    // ==========================================

    [Fact]
    public void AllPermissions_AreNotEmpty()
    {
        Assert.All(
            GradePermissions.All,
            permission =>
            {
                Assert.False(
                    string.IsNullOrWhiteSpace(
                        permission));
            });
    }
}
