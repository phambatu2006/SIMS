
using System;

using SIMS.Application.Authorization;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeAuthorizationContextTests
{
    // ==========================================
    // 1. VALID IDENTITY
    // ==========================================

    [Fact]
    public void ValidIdentity_IsAuthenticated()
    {
        var context = new GradeAuthorizationContext(
            1,
            true,
            new[] { "Administrator" },
            new[] { GradePermissions.Review });

        Assert.True(context.HasValidIdentity());
        Assert.Equal(1, context.UserId);
    }

    // ==========================================
    // 2. INVALID USER IDS
    // ==========================================

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void InvalidUserId_IsRejected(int userId)
    {
        var context = new GradeAuthorizationContext(
            userId,
            true,
            new[] { "Administrator" },
            new[] { GradePermissions.Review });

        Assert.False(context.HasValidIdentity());
        Assert.False(context.CanReview());
    }

    // ==========================================
    // 3. UNAUTHENTICATED USER
    // ==========================================

    [Fact]
    public void AnonymousUser_CannotReview()
    {
        var context = new GradeAuthorizationContext(
            1,
            false,
            new[] { "Administrator" },
            new[] { GradePermissions.Review });

        Assert.False(context.HasValidIdentity());
        Assert.False(context.CanReview());
    }

    // ==========================================
    // 4. ADMIN REVIEW
    // ==========================================

    [Fact]
    public void AdminWithPermission_CanReview()
    {
        var context = new GradeAuthorizationContext(
            1,
            true,
            new[] { "Administrator" },
            new[] { GradePermissions.Review });

        Assert.True(context.CanReview());
    }

    // ==========================================
    // 5. ADMIN WITHOUT PERMISSION
    // ==========================================

    [Fact]
    public void AdminWithoutPermission_CannotReview()
    {
        var context = new GradeAuthorizationContext(
            1,
            true,
            new[] { "Administrator" },
            Array.Empty<string>());

        Assert.False(context.CanReview());
    }

    // ==========================================
    // 6. LECTURER CANNOT REVIEW
    // ==========================================

    [Fact]
    public void Lecturer_CannotReview()
    {
        var context = new GradeAuthorizationContext(
            2,
            true,
            new[] { "Lecturer" },
            new[] { GradePermissions.Review });

        Assert.False(context.CanReview());
    }

    // ==========================================
    // 7. ADMIN PUBLISH
    // ==========================================

    [Fact]
    public void AdminWithPermission_CanPublish()
    {
        var context = new GradeAuthorizationContext(
            1,
            true,
            new[] { "Administrator" },
            new[] { GradePermissions.Publish });

        Assert.True(context.CanPublish());
    }

    // ==========================================
    // 8. LECTURER ENTER GRADES
    // ==========================================

    [Fact]
    public void LecturerWithPermission_CanEnterGrades()
    {
        var context = new GradeAuthorizationContext(
            2,
            true,
            new[] { "Lecturer" },
            new[] { GradePermissions.Enter });

        Assert.True(context.CanEnterGrades());
    }

    // ==========================================
    // 9. LECTURER SUBMIT GRADES
    // ==========================================

    [Fact]
    public void LecturerWithPermission_CanSubmit()
    {
        var context = new GradeAuthorizationContext(
            2,
            true,
            new[] { "Lecturer" },
            new[] { GradePermissions.Submit });

        Assert.True(context.CanSubmit());
    }

    // ==========================================
    // 10. STUDENT CANNOT ENTER GRADES
    // ==========================================

    [Fact]
    public void Student_CannotEnterGrades()
    {
        var context = new GradeAuthorizationContext(
            3,
            true,
            new[] { "Student" },
            new[] { GradePermissions.Enter });

        Assert.False(context.CanEnterGrades());
    }

    // ==========================================
    // 11. NO ROLE
    // ==========================================

    [Fact]
    public void NoRole_CannotReview()
    {
        var context = new GradeAuthorizationContext(
            1,
            true,
            Array.Empty<string>(),
            new[] { GradePermissions.Review });

        Assert.False(context.CanReview());
    }

    // ==========================================
    // 12. NO PERMISSION
    // ==========================================

    [Fact]
    public void NoPermission_CannotEnterGrades()
    {
        var context = new GradeAuthorizationContext(
            2,
            true,
            new[] { "Lecturer" },
            Array.Empty<string>());

        Assert.False(context.CanEnterGrades());
    }

    // ==========================================
    // 13. DUPLICATE ROLES
    // ==========================================

    [Fact]
    public void DuplicateRoles_AreRemoved()
    {
        var context = new GradeAuthorizationContext(
            1,
            true,
            new[] { "Administrator", "Administrator", "Lecturer" },
            Array.Empty<string>());

        Assert.Equal(2, context.Roles.Count);
    }

    // ==========================================
    // 14. DUPLICATE PERMISSIONS
    // ==========================================

    [Fact]
    public void DuplicatePermissions_AreRemoved()
    {
        var context = new GradeAuthorizationContext(
            1,
            true,
            new[] { "Administrator" },
            new[]
            {
                GradePermissions.Review,
                GradePermissions.Review
            });

        Assert.Single(context.Permissions);
    }

    // ==========================================
    // 15. NULL COLLECTIONS
    // ==========================================

    [Fact]
    public void NullCollections_AreSafe()
    {
        var context = new GradeAuthorizationContext(
            1,
            true,
            null,
            null);

        Assert.Empty(context.Roles);
        Assert.Empty(context.Permissions);
        Assert.False(context.CanReview());
    }

    // ==========================================
    // 16. MULTIPLE ACTIVE ROLES
    // ==========================================

    [Fact]
    public void MultipleRoles_AdminCanReview()
    {
        var context = new GradeAuthorizationContext(
            1,
            true,
            new[] { "Student", "Administrator" },
            new[] { GradePermissions.Review });

        Assert.True(context.CanReview());
    }

    // ==========================================
    // 17. UNKNOWN ROLE
    // ==========================================

    [Fact]
    public void UnknownRole_IsRejected()
    {
        var context = new GradeAuthorizationContext(
            1,
            true,
            new[] { "Guest" },
            new[] { GradePermissions.Review });

        Assert.False(context.CanReview());
    }

    // ==========================================
    // 18. CASE SENSITIVE ROLE MATCHING
    // ==========================================

    [Fact]
    public void RoleMatching_IsCaseSensitive()
    {
        var context = new GradeAuthorizationContext(
            1,
            true,
            new[] { "admin" },
            new[] { GradePermissions.Review });

        Assert.False(context.CanReview());
    }

    // ==========================================
    // 19. INVALID PERMISSION
    // ==========================================

    [Fact]
    public void UnknownPermission_IsRejected()
    {
        var context = new GradeAuthorizationContext(
            1,
            true,
            new[] { "Administrator" },
            new[] { "grades.unknown" });

        Assert.False(context.CanReview());
    }

    // ==========================================
    // 20. ROLE AND PERMISSION COMBINATION
    // ==========================================

    [Fact]
    public void RoleAndPermission_MustBothMatch()
    {
        var context = new GradeAuthorizationContext(
            2,
            true,
            new[] { "Lecturer" },
            new[] { GradePermissions.Enter });

        Assert.True(
            context.HasRoleAndPermission(
                "Lecturer",
                GradePermissions.Enter));

        Assert.False(
            context.HasRoleAndPermission(
                "Lecturer",
                GradePermissions.Review));

        Assert.False(
            context.HasRoleAndPermission(
                "Administrator",
                GradePermissions.Enter));
    }
}
