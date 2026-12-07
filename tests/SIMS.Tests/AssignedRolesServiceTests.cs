
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;

using SIMS.Domain.IdentityAcademic;
using SIMS.Domain.Security;

using Xunit;

namespace SIMS.Tests;

public sealed class AssignedRolesServiceTests
{
    // ==========================================
    // 1. Get Active Roles Successfully
    // ==========================================

    [Fact]
    public async Task GetActiveRoles_ReturnsCorrectRoleNames()
    {
        var repository = new FakeRoleRepository();

        repository.Assignments.Add(new UserRoleAssignment
        {
            AssignmentId = 10,
            UserId = 2,
            RoleId = 4,
            Status = "Active",
            AssignedAt = DateTime.UtcNow
        });

        repository.Assignments.Add(new UserRoleAssignment
        {
            AssignmentId = 11,
            UserId = 2,
            RoleId = 3,
            Status = "Active",
            AssignedAt = DateTime.UtcNow
        });

        var service = CreateService(repository);

        var result = await service
            .GetActiveRolesByUserIdAsync(2);

        Assert.Equal(2, result.Count);
        Assert.Equal("Lecturer", result[0].RoleName);
        Assert.Equal("Student", result[1].RoleName);

        Assert.All(
            result,
            role => Assert.Equal("Active", role.Status));
    }

    // ==========================================
    // 2. Account Without Roles
    // ==========================================

    [Fact]
    public async Task GetActiveRoles_NoAssignments_ReturnsEmpty()
    {
        var repository = new FakeRoleRepository();

        var service = CreateService(repository);

        var result = await service
            .GetActiveRolesByUserIdAsync(2);

        Assert.Empty(result);
    }

    // ==========================================
    // 3. Invalid User ID
    // ==========================================

    [Fact]
    public async Task GetActiveRoles_InvalidUserId_ReturnsEmpty()
    {
        var repository = new FakeRoleRepository();

        var service = CreateService(repository);

        var result = await service
            .GetActiveRolesByUserIdAsync(0);

        Assert.Empty(result);
    }

    // ==========================================
    // 4. Inactive Roles Are Excluded
    // ==========================================

    [Fact]
    public async Task GetActiveRoles_ExcludesInactiveAssignments()
    {
        var repository = new FakeRoleRepository();

        repository.Assignments.Add(new UserRoleAssignment
        {
            AssignmentId = 20,
            UserId = 2,
            RoleId = 4,
            Status = "Inactive",
            AssignedAt = DateTime.UtcNow
        });

        repository.Assignments.Add(new UserRoleAssignment
        {
            AssignmentId = 21,
            UserId = 2,
            RoleId = 3,
            Status = "Active",
            AssignedAt = DateTime.UtcNow
        });

        var service = CreateService(repository);

        var result = await service
            .GetActiveRolesByUserIdAsync(2);

        Assert.Single(result);
        Assert.Equal("Lecturer", result[0].RoleName);
    }

    // ==========================================
    // 5. Missing Role Definition
    // ==========================================

    [Fact]
    public async Task GetActiveRoles_UnknownRole_IsExcluded()
    {
        var repository = new FakeRoleRepository();

        repository.Assignments.Add(new UserRoleAssignment
        {
            AssignmentId = 30,
            UserId = 2,
            RoleId = 999,
            Status = "Active",
            AssignedAt = DateTime.UtcNow
        });

        var service = CreateService(repository);

        var result = await service
            .GetActiveRolesByUserIdAsync(2);

        Assert.Empty(result);
    }

    // ==========================================
    // 6. Create Service
    // ==========================================

    private static UserRoleAssignmentService CreateService(
        FakeRoleRepository roleRepository)
    {
        return new UserRoleAssignmentService(
            new FakeAccountRepository(),
            roleRepository,
            new FakeUnitOfWork());
    }

    // ==========================================
    // 7. Fake Account Repository
    // ==========================================

    private sealed class FakeAccountRepository
        : IUserAccountRepository
    {
        public Task<UserAccount?> GetByUsernameAsync(
            string username,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<UserAccount?>(null);
        }

        public Task<UserAccount?> GetByIdAsync(
            int userId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<UserAccount?>(null);
        }

        public Task<IReadOnlyList<UserAccount>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<UserAccount> result =
                Array.Empty<UserAccount>();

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
    // 8. Fake Role Repository
    // ==========================================

    private sealed class FakeRoleRepository
        : IUserRoleAssignmentRepository
    {
        private readonly List<Role> _roles = new()
        {
            new Role
            {
                RoleId = 3,
                RoleName = "Lecturer"
            },
            new Role
            {
                RoleId = 4,
                RoleName = "Student"
            }
        };

        public List<UserRoleAssignment> Assignments
        {
            get;
        } = new();

        public Task<IReadOnlyList<Role>> GetAllRolesAsync(
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<Role> result = _roles.ToList();

            return Task.FromResult(result);
        }

        public Task<bool> RoleExistsAsync(
            int roleId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                _roles.Any(r => r.RoleId == roleId));
        }

        public Task<bool> HasActiveRoleAsync(
            int userId,
            int roleId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                Assignments.Any(a =>
                    a.UserId == userId &&
                    a.RoleId == roleId &&
                    a.Status == "Active"));
        }

        public Task<IReadOnlyList<UserRoleAssignment>>
            GetActiveAssignmentsByUserIdAsync(
                int userId,
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<UserRoleAssignment> result =
                Assignments
                    .Where(a =>
                        a.UserId == userId &&
                        a.Status == "Active")
                    .ToList();

            return Task.FromResult(result);
        }

        public Task AddAsync(
            UserRoleAssignment assignment,
            CancellationToken cancellationToken = default)
        {
            Assignments.Add(assignment);

            return Task.CompletedTask;
        }
    }

    // ==========================================
    // 9. Fake UnitOfWork
    // ==========================================

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(1);
        }
    }
}
