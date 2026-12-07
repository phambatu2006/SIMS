
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Contracts.Accounts;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;

using SIMS.Domain.IdentityAcademic;
using SIMS.Domain.Security;

using Xunit;

namespace SIMS.Tests;

public sealed class RoleRevocationServiceTests
{
    // ==========================================
    // UT01: Protect Last Administrator
    // ==========================================

    [Fact]
    public async Task Revoke_LastAdministrator_IsRejected()
    {
        var test = new TestContext();

        test.Roles.AdministratorCount = 1;

        var request = new RevokeUserRoleRequest
        {
            UserId = 2,
            AssignmentId = 100
        };

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => test.Service.RevokeRoleAsync(request));

        Assert.Contains(
            "last active Administrator",
            exception.Message);

        // The last Administrator must stay Active.
        Assert.Equal(
            "Active",
            test.Roles.AdministratorAssignment.Status);

        Assert.Equal(0, test.UnitOfWork.SaveCount);
    }

    // ==========================================
    // UT02: Revoke Administrator When Safe
    // ==========================================

    [Fact]
    public async Task Revoke_WithTwoAdministrators_Succeeds()
    {
        var test = new TestContext();

        test.Roles.AdministratorCount = 2;

        var request = new RevokeUserRoleRequest
        {
            UserId = 2,
            AssignmentId = 100
        };

        await test.Service.RevokeRoleAsync(request);

        // Revocation must produce "Revoked".
        Assert.Equal(
            "Revoked",
            test.Roles.AdministratorAssignment.Status);

        Assert.Equal(1, test.UnitOfWork.SaveCount);
        Assert.Equal(1, test.Transaction.ExecuteCount);
    }

    // ==========================================
    // UT03: Revoke Regular Role
    // ==========================================

    [Fact]
    public async Task Revoke_StudentRole_Succeeds()
    {
        var test = new TestContext();

        var request = new RevokeUserRoleRequest
        {
            UserId = 2,
            AssignmentId = 200
        };

        await test.Service.RevokeRoleAsync(request);

        // Check StudentAssignment, not Administrator.
        Assert.Equal(
            "Revoked",
            test.Roles.StudentAssignment.Status);

        // Administrator role must not be changed.
        Assert.Equal(
            "Active",
            test.Roles.AdministratorAssignment.Status);

        Assert.Equal(1, test.UnitOfWork.SaveCount);
    }

    // ==========================================
    // UT04: Assignment Does Not Exist
    // ==========================================

    [Fact]
    public async Task Revoke_MissingAssignment_IsRejected()
    {
        var test = new TestContext();

        var request = new RevokeUserRoleRequest
        {
            UserId = 2,
            AssignmentId = 999
        };

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => test.Service.RevokeRoleAsync(request));

        Assert.Contains(
            "does not exist",
            exception.Message);

        Assert.Equal(
            "Active",
            test.Roles.AdministratorAssignment.Status);

        Assert.Equal(
            "Active",
            test.Roles.StudentAssignment.Status);

        Assert.Equal(0, test.UnitOfWork.SaveCount);
    }

    // ==========================================
    // UT05: Account Does Not Exist
    // ==========================================

    [Fact]
    public async Task Revoke_MissingAccount_IsRejected()
    {
        var test = new TestContext();

        var request = new RevokeUserRoleRequest
        {
            UserId = 999,
            AssignmentId = 200
        };

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => test.Service.RevokeRoleAsync(request));

        Assert.Contains(
            "User account does not exist",
            exception.Message);

        Assert.Equal(0, test.UnitOfWork.SaveCount);
    }

    // ==========================================
    // UT06: Invalid Request
    // ==========================================

    [Fact]
    public async Task Revoke_InvalidRequest_IsRejected()
    {
        var test = new TestContext();

        var request = new RevokeUserRoleRequest
        {
            UserId = 0,
            AssignmentId = 0
        };

        await Assert.ThrowsAsync<ValidationException>(
            () => test.Service.RevokeRoleAsync(request));

        Assert.Equal(0, test.Transaction.ExecuteCount);
        Assert.Equal(0, test.UnitOfWork.SaveCount);
    }

    // ==========================================
    // Test Context
    // ==========================================

    private sealed class TestContext
    {
        public FakeAccountRepository Accounts { get; } =
            new();

        public FakeRevocationRepository Roles { get; } =
            new();

        public FakeTransaction Transaction { get; } =
            new();

        public FakeUnitOfWork UnitOfWork { get; } =
            new();

        public RoleRevocationService Service { get; }

        public TestContext()
        {
            Service = new RoleRevocationService(
                Accounts,
                Roles,
                Transaction,
                UnitOfWork);
        }
    }

    // ==========================================
    // Fake User Account Repository
    // ==========================================

    private sealed class FakeAccountRepository
        : IUserAccountRepository
    {
        private readonly UserAccount _account = new()
        {
            UserId = 2,
            Username = "sims.test",
            PasswordHash = "test-hash",
            Status = "Active",
            IsLocked = false
        };

        public Task<UserAccount?> GetByIdAsync(
            int userId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<UserAccount?>(
                userId == 2 ? _account : null);
        }

        public Task<UserAccount?> GetByUsernameAsync(
            string username,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<UserAccount?>(
                username == _account.Username
                    ? _account
                    : null);
        }

        public Task<IReadOnlyList<UserAccount>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<UserAccount> result =
                new[] { _account };

            return Task.FromResult(result);
        }

        public Task AddAsync(
            UserAccount account,
            CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
    }

    // ==========================================
    // Fake Revocation Repository
    // ==========================================

    private sealed class FakeRevocationRepository
        : IRoleRevocationRepository
    {
        public int AdministratorCount { get; set; } = 1;

        public UserRoleAssignment AdministratorAssignment
        {
            get;
        } = new()
        {
            AssignmentId = 100,
            UserId = 2,
            RoleId = 1,
            Status = "Active",
            AssignedAt = DateTime.UtcNow
        };

        public UserRoleAssignment StudentAssignment
        {
            get;
        } = new()
        {
            AssignmentId = 200,
            UserId = 2,
            RoleId = 4,
            Status = "Active",
            AssignedAt = DateTime.UtcNow
        };

        public Task<UserRoleAssignment?>
            GetActiveAssignmentAsync(
                long assignmentId,
                int userId,
                CancellationToken cancellationToken = default)
        {
            var assignments = new[]
            {
                AdministratorAssignment,
                StudentAssignment
            };

            var result = assignments.FirstOrDefault(
                a => a.AssignmentId == assignmentId &&
                     a.UserId == userId &&
                     a.Status == "Active");

            return Task.FromResult(result);
        }

        public Task<int?> GetAdministratorRoleIdAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<int?>(1);
        }

        public Task<int> CountActiveAdministratorsAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(AdministratorCount);
        }

        public void MarkInactive(
            UserRoleAssignment assignment)
        {
            ArgumentNullException.ThrowIfNull(assignment);

            if (assignment.Status != "Active")
            {
                throw new InvalidOperationException(
                    "Only active roles can be revoked.");
            }

            // Use the status supported by SIMSDB.
            assignment.Status = "Revoked";
        }
    }

    // ==========================================
    // Fake Transaction
    // ==========================================

    private sealed class FakeTransaction
        : IRoleRevocationTransaction
    {
        public int ExecuteCount { get; private set; }

        public async Task ExecuteAsync(
            Func<CancellationToken, Task> operation,
            CancellationToken cancellationToken = default)
        {
            ExecuteCount++;

            await operation(cancellationToken);
        }
    }

    // ==========================================
    // Fake UnitOfWork
    // ==========================================

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }

        public Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            SaveCount++;

            return Task.FromResult(1);
        }
    }
}
