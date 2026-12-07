
using Microsoft.EntityFrameworkCore;
using SIMS.Domain.Security;
using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Repositories;

namespace SIMS.Tests;

public sealed class UserPermissionRepositoryTests
{
    // ==========================================
    // 1. Create In-Memory Database
    // ==========================================

    private static SIMSDbContext CreateContext()
    {
        var options =
            new DbContextOptionsBuilder<SIMSDbContext>()
                .UseInMemoryDatabase(
                    Guid.NewGuid().ToString("N"))
                .Options;

        return new SIMSDbContext(options);
    }

    // ==========================================
    // 2. Seed Test Permissions
    // ==========================================

    private static async Task SeedPermissionsAsync(
        SIMSDbContext context)
    {
        context.Roles.AddRange(
            new Role
            {
                RoleId = 1,
                RoleName = "Admin"
            },
            new Role
            {
                RoleId = 2,
                RoleName = "Staff"
            }
        );

        context.Permissions.AddRange(
            new Permission
            {
                PermissionId = 1,
                PermissionCode = "Students.View",
                PermissionName = "View Students"
            },
            new Permission
            {
                PermissionId = 2,
                PermissionCode = "Students.Create",
                PermissionName = "Create Students"
            },
            new Permission
            {
                PermissionId = 3,
                PermissionCode = "Students.Update",
                PermissionName = "Update Students"
            }
        );

        context.RolePermissions.AddRange(
            new RolePermission
            {
                RoleId = 1,
                PermissionId = 1
            },
            new RolePermission
            {
                RoleId = 1,
                PermissionId = 2
            },
            new RolePermission
            {
                RoleId = 2,
                PermissionId = 1
            },
            new RolePermission
            {
                RoleId = 2,
                PermissionId = 3
            }
        );

        await context.SaveChangesAsync();
    }

    // ==========================================
    // 3. Active Role Returns Permissions
    // ==========================================

    [Fact]
    public async Task GetPermissions_ActiveRole_ReturnsPermissions()
    {
        using var context = CreateContext();

        await SeedPermissionsAsync(context);

        context.UserRoleAssignments.Add(
            new UserRoleAssignment
            {
                AssignmentId = 1,
                UserId = 1,
                RoleId = 1,
                AssignedAt = DateTime.UtcNow,
                Status = "Active"
            });

        await context.SaveChangesAsync();

        var repository =
            new UserPermissionRepository(context);

        var result =
            await repository.GetPermissionsByUserIdAsync(1);

        Assert.Equal(2, result.Count);

        Assert.Contains("Students.View", result);
        Assert.Contains("Students.Create", result);
    }

    // ==========================================
    // 4. Inactive Role Returns No Permissions
    // ==========================================

    [Fact]
    public async Task GetPermissions_InactiveRole_ReturnsEmpty()
    {
        using var context = CreateContext();

        await SeedPermissionsAsync(context);

        context.UserRoleAssignments.Add(
            new UserRoleAssignment
            {
                AssignmentId = 1,
                UserId = 1,
                RoleId = 1,
                AssignedAt = DateTime.UtcNow,
                Status = "Inactive"
            });

        await context.SaveChangesAsync();

        var repository =
            new UserPermissionRepository(context);

        var result =
            await repository.GetPermissionsByUserIdAsync(1);

        Assert.Empty(result);
    }

    // ==========================================
    // 5. Duplicate Permissions Are Removed
    // ==========================================

    [Fact]
    public async Task GetPermissions_MultipleRoles_ReturnsDistinct()
    {
        using var context = CreateContext();

        await SeedPermissionsAsync(context);

        context.UserRoleAssignments.AddRange(
            new UserRoleAssignment
            {
                AssignmentId = 1,
                UserId = 1,
                RoleId = 1,
                AssignedAt = DateTime.UtcNow,
                Status = "Active"
            },
            new UserRoleAssignment
            {
                AssignmentId = 2,
                UserId = 1,
                RoleId = 2,
                AssignedAt = DateTime.UtcNow,
                Status = "Active"
            }
        );

        await context.SaveChangesAsync();

        var repository =
            new UserPermissionRepository(context);

        var result =
            await repository.GetPermissionsByUserIdAsync(1);

        Assert.Equal(3, result.Count);

        Assert.Equal(
            1,
            result.Count(p => p == "Students.View"));

        Assert.Contains("Students.Create", result);
        Assert.Contains("Students.Update", result);
    }

    // ==========================================
    // 6. User Without Role Returns Empty
    // ==========================================

    [Fact]
    public async Task GetPermissions_NoRole_ReturnsEmpty()
    {
        using var context = CreateContext();

        await SeedPermissionsAsync(context);

        var repository =
            new UserPermissionRepository(context);

        var result =
            await repository.GetPermissionsByUserIdAsync(1);

        Assert.Empty(result);
    }

    // ==========================================
    // 7. Invalid User ID Returns Empty
    // ==========================================

    [Fact]
    public async Task GetPermissions_InvalidUserId_ReturnsEmpty()
    {
        using var context = CreateContext();

        var repository =
            new UserPermissionRepository(context);

        var result =
            await repository.GetPermissionsByUserIdAsync(0);

        Assert.Empty(result);
    }

    // ==========================================
    // 8. Permissions Belong To Correct User
    // ==========================================

    [Fact]
    public async Task GetPermissions_DifferentUsers_IsolatesPermissions()
    {
        using var context = CreateContext();

        await SeedPermissionsAsync(context);

        context.UserRoleAssignments.AddRange(
            new UserRoleAssignment
            {
                AssignmentId = 1,
                UserId = 1,
                RoleId = 1,
                AssignedAt = DateTime.UtcNow,
                Status = "Active"
            },
            new UserRoleAssignment
            {
                AssignmentId = 2,
                UserId = 2,
                RoleId = 2,
                AssignedAt = DateTime.UtcNow,
                Status = "Active"
            }
        );

        await context.SaveChangesAsync();

        var repository =
            new UserPermissionRepository(context);

        var user1Permissions =
            await repository.GetPermissionsByUserIdAsync(1);

        var user2Permissions =
            await repository.GetPermissionsByUserIdAsync(2);

        Assert.Contains(
            "Students.Create",
            user1Permissions);

        Assert.DoesNotContain(
            "Students.Update",
            user1Permissions);

        Assert.Contains(
            "Students.Update",
            user2Permissions);

        Assert.DoesNotContain(
            "Students.Create",
            user2Permissions);
    }
}
