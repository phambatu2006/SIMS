
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using SIMS.Application.Interfaces;
using SIMS.Domain.Security;
using SIMS.Infrastructure;
using SIMS.Infrastructure.Persistence;

using Xunit;

namespace SIMS.Tests;

public sealed class UserRoleAssignmentIntegrationTests
{
    // ==========================================
    // 1. IT01 - Save Valid Role Assignment
    // ==========================================

    [Fact]
    public async Task ValidRoleAssignment_SavesSuccessfully()
    {
        await using var provider = CreateServiceProvider();

        await using var scope =
            provider.CreateAsyncScope();

        var db = scope.ServiceProvider
            .GetRequiredService<SIMSDbContext>();

        var unitOfWork = scope.ServiceProvider
            .GetRequiredService<IUnitOfWork>();

        var (userId, roleId) =
            await FindAvailablePairAsync(db);

        // All test changes will be rolled back.
        await using var transaction =
            await db.Database.BeginTransactionAsync();

        try
        {
            var assignment = new UserRoleAssignment
            {
                UserId = userId,
                RoleId = roleId,
                AssignedAt = DateTime.UtcNow,
                Status = "Active"
            };

            db.UserRoleAssignments.Add(assignment);

            var affectedRows =
                await unitOfWork.SaveChangesAsync();

            Assert.True(affectedRows > 0);
            Assert.True(assignment.AssignmentId > 0);

            var exists = await db.UserRoleAssignments
                .AsNoTracking()
                .AnyAsync(a =>
                    a.UserId == userId &&
                    a.RoleId == roleId &&
                    a.Status == "Active");

            Assert.True(exists);
        }
        finally
        {
            await transaction.RollbackAsync();
        }
    }

    // ==========================================
    // 2. IT02 - Duplicate Active Role
    // ==========================================

    [Fact]
    public async Task DuplicateActiveRole_ThrowsValidationException()
    {
        await using var provider = CreateServiceProvider();

        await using var scope =
            provider.CreateAsyncScope();

        var db = scope.ServiceProvider
            .GetRequiredService<SIMSDbContext>();

        var unitOfWork = scope.ServiceProvider
            .GetRequiredService<IUnitOfWork>();

        var (userId, roleId) =
            await FindAvailablePairAsync(db);

        await using var transaction =
            await db.Database.BeginTransactionAsync();

        try
        {
            // First assignment: valid.
            var firstAssignment = new UserRoleAssignment
            {
                UserId = userId,
                RoleId = roleId,
                AssignedAt = DateTime.UtcNow,
                Status = "Active"
            };

            db.UserRoleAssignments.Add(firstAssignment);

            await unitOfWork.SaveChangesAsync();

            // Second assignment: same UserId and RoleId.
            var duplicateAssignment = new UserRoleAssignment
            {
                UserId = userId,
                RoleId = roleId,
                AssignedAt = DateTime.UtcNow,
                Status = "Active"
            };

            db.UserRoleAssignments.Add(
                duplicateAssignment);

            // UnitOfWork must translate the known
            // SQL Server unique-index error.
            var exception =
                await Assert.ThrowsAsync<ValidationException>(
                    () => unitOfWork.SaveChangesAsync());

            Assert.Contains(
                "already assigned",
                exception.Message,
                StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            // No test assignment remains in SIMSDB.
            await transaction.RollbackAsync();
        }
    }

    // ==========================================
    // 3. Create SQL Server Service Provider
    // ==========================================

    private static ServiceProvider CreateServiceProvider()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:SIMSConnection"] =
                        "Server=.\\SQLEXPRESS;" +
                        "Database=SIMSDB;" +
                        "Trusted_Connection=True;" +
                        "TrustServerCertificate=True;"
                })
            .Build();

        var services = new ServiceCollection();

        services.AddLogging();

        services.AddInfrastructure(configuration);

        return services.BuildServiceProvider(
            validateScopes: true);
    }

    // ==========================================
    // 4. Find Safe Test User And Role
    // ==========================================

    private static async Task<(int UserId, int RoleId)>
        FindAvailablePairAsync(SIMSDbContext db)
    {
        // Never select the known primary admin.
        // Use only active, unlocked non-admin accounts.
        var userIds = await db.UserAccounts
            .AsNoTracking()
            .Where(u =>
                u.UserId != 1 &&
                u.Status == "Active" &&
                !u.IsLocked &&
                u.Username != "Admin.sims@gmail.com")
            .OrderBy(u => u.UserId)
            .Select(u => u.UserId)
            .ToListAsync();

        // Never test by assigning Administrator.
        // Prefer Student when available.
        var roleIds = await db.Roles
            .AsNoTracking()
            .Where(r => r.RoleName != "Administrator")
            .OrderBy(r =>
                r.RoleName == "Student" ? 0 : 1)
            .ThenBy(r => r.RoleId)
            .Select(r => r.RoleId)
            .ToListAsync();

        foreach (var userId in userIds)
        {
            foreach (var roleId in roleIds)
            {
                var alreadyAssigned =
                    await db.UserRoleAssignments
                        .AsNoTracking()
                        .AnyAsync(a =>
                            a.UserId == userId &&
                            a.RoleId == roleId &&
                            a.Status == "Active");

                if (!alreadyAssigned)
                {
                    return (userId, roleId);
                }
            }
        }

        throw new InvalidOperationException(
            "No suitable non-admin account and role pair " +
            "was found for integration testing. " +
            "Create a dedicated non-admin test account " +
            "with an available role before rerunning.");
    }
}
