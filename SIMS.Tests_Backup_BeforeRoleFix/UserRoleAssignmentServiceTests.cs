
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

public sealed class UserRoleAssignmentServiceTests
{
    // ==========================================
    // 1. Get All Available Roles
    // ==========================================

    [Fact]
    public async Task GetAllRoles_ReturnsAvailableRoles()
    {
        var accountRepository = new FakeAccountRepository();
        var roleRepository = new FakeRoleRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new UserRoleAssignmentService(
            accountRepository,
            roleRepository,
            unitOfWork);

        var roles = await service.GetAllRolesAsync();

        Assert.Equal(2, roles.Count);
        Assert.Contains(roles, r => r.RoleName == "Student");
        Assert.Contains(roles, r => r.RoleName == "Lecturer");
    }

    // ==========================================
    // 2. Invalid User ID
    // ==========================================

    [Fact]
    public async Task AssignRole_InvalidUserId_ThrowsValidation()
    {
        var accountRepository = new FakeAccountRepository();
        var roleRepository = new FakeRoleRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new UserRoleAssignmentService(
            accountRepository,
            roleRepository,
            unitOfWork);

        var request = new AssignUserRoleRequest
        {
            UserId = 0,
            RoleId = 1
        };

        await Assert.ThrowsAsync<ValidationException>(
            () => service.AssignRoleAsync(request));

        Assert.Equal(0, unitOfWork.SaveCount);
        Assert.Empty(roleRepository.AddedAssignments);
    }

    // ==========================================
    // 3. Account Does Not Exist
    // ==========================================

    [Fact]
    public async Task AssignRole_AccountNotFound_ThrowsValidation()
    {
        var accountRepository = new FakeAccountRepository();
        var roleRepository = new FakeRoleRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new UserRoleAssignmentService(
            accountRepository,
            roleRepository,
            unitOfWork);

        var request = new AssignUserRoleRequest
        {
            UserId = 999,
            RoleId = 1
        };

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.AssignRoleAsync(request));

        Assert.Contains(
            "User account does not exist",
            exception.Message);

        Assert.Equal(0, unitOfWork.SaveCount);
        Assert.Empty(roleRepository.AddedAssignments);
    }

    // ==========================================
    // 4. Role Does Not Exist
    // ==========================================

    [Fact]
    public async Task AssignRole_RoleNotFound_ThrowsValidation()
    {
        var accountRepository = new FakeAccountRepository();
        var roleRepository = new FakeRoleRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new UserRoleAssignmentService(
            accountRepository,
            roleRepository,
            unitOfWork);

        var request = new AssignUserRoleRequest
        {
            UserId = 1,
            RoleId = 999
        };

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.AssignRoleAsync(request));

        Assert.Contains(
            "Selected role does not exist",
            exception.Message);

        Assert.Equal(0, unitOfWork.SaveCount);
        Assert.Empty(roleRepository.AddedAssignments);
    }

    // ==========================================
    // 5. Duplicate Active Role
    // ==========================================

    [Fact]
    public async Task AssignRole_DuplicateRole_ThrowsValidation()
    {
        var accountRepository = new FakeAccountRepository();
        var roleRepository = new FakeRoleRepository();
        var unitOfWork = new FakeUnitOfWork();

        roleRepository.ExistingActiveAssignments.Add(
            (1, 1));

        var service = new UserRoleAssignmentService(
            accountRepository,
            roleRepository,
            unitOfWork);

        var request = new AssignUserRoleRequest
        {
            UserId = 1,
            RoleId = 1
        };

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.AssignRoleAsync(request));

        Assert.Contains(
            "already assigned",
            exception.Message);

        Assert.Equal(0, unitOfWork.SaveCount);
        Assert.Empty(roleRepository.AddedAssignments);
    }

    // ==========================================
    // 6. Valid Role Assignment
    // ==========================================

    [Fact]
    public async Task AssignRole_ValidRequest_SavesAssignment()
    {
        var accountRepository = new FakeAccountRepository();
        var roleRepository = new FakeRoleRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new UserRoleAssignmentService(
            accountRepository,
            roleRepository,
            unitOfWork);

        var request = new AssignUserRoleRequest
        {
            UserId = 1,
            RoleId = 1
        };

        await service.AssignRoleAsync(request);

        Assert.Single(roleRepository.AddedAssignments);
        Assert.Equal(1, unitOfWork.SaveCount);

        var assignment =
            roleRepository.AddedAssignments.Single();

        Assert.Equal(1, assignment.UserId);
        Assert.Equal(1, assignment.RoleId);
        Assert.Equal("Active", assignment.Status);

        Assert.True(
            assignment.AssignedAt <= DateTime.UtcNow);

        Assert.True(
            assignment.AssignedAt >
            DateTime.UtcNow.AddMinutes(-1));
    }

    // ==========================================
    // 7. Error During Save
    // ==========================================

    [Fact]
    public async Task AssignRole_SaveValidationError_IsPropagated()
    {
        var accountRepository = new FakeAccountRepository();
        var roleRepository = new FakeRoleRepository();

        var unitOfWork = new FakeUnitOfWork
        {
            ThrowValidationError = true
        };

        var service = new UserRoleAssignmentService(
            accountRepository,
            roleRepository,
            unitOfWork);

        var request = new AssignUserRoleRequest
        {
            UserId = 1,
            RoleId = 1
        };

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.AssignRoleAsync(request));

        Assert.Contains(
            "already assigned",
            exception.Message);

        Assert.Single(roleRepository.AddedAssignments);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    // ==========================================
    // 8. Fake User Account Repository
    // ==========================================

    private sealed class FakeAccountRepository
        : IUserAccountRepository
    {
        private readonly List<UserAccount> _accounts = new()
        {
            new UserAccount
            {
                UserId = 1,
                Username = "test.student",
                Status = "Active",
                IsLocked = false
            }
        };

        public Task<UserAccount?> GetByUsernameAsync(
            string username,
            CancellationToken cancellationToken = default)
        {
            var account = _accounts.FirstOrDefault(
                a => a.Username == username);

            return Task.FromResult(account);
        }

        public Task<UserAccount?> GetByIdAsync(
            int userId,
            CancellationToken cancellationToken = default)
        {
            var account = _accounts.FirstOrDefault(
                a => a.UserId == userId);

            return Task.FromResult(account);
        }

        public Task<IReadOnlyList<UserAccount>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<UserAccount> result =
                _accounts.ToList();

            return Task.FromResult(result);
        }

        public Task AddAsync(
            UserAccount account,
            CancellationToken cancellationToken = default)
        {
            _accounts.Add(account);

            return Task.CompletedTask;
        }
    }

    // ==========================================
    // 9. Fake Role Assignment Repository
    // ==========================================

    private sealed class FakeRoleRepository
        : IUserRoleAssignmentRepository
    {
        private readonly List<Role> _roles = new()
        {
            new Role
            {
                RoleId = 1,
                RoleName = "Student"
            },
            new Role
            {
                RoleId = 2,
                RoleName = "Lecturer"
            }
        };

        public List<UserRoleAssignment>
            AddedAssignments
        { get; } = new();

        public HashSet<(int UserId, int RoleId)>
            ExistingActiveAssignments
        { get; } = new();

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
            var exists = _roles.Any(
                r => r.RoleId == roleId);

            return Task.FromResult(exists);
        }

        public Task<bool> HasActiveRoleAsync(
            int userId,
            int roleId,
            CancellationToken cancellationToken = default)
        {
            var exists = ExistingActiveAssignments.Contains(
                (userId, roleId));

            return Task.FromResult(exists);
        }

        public Task<IReadOnlyList<UserRoleAssignment>>
            GetActiveAssignmentsByUserIdAsync(
                int userId,
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<UserRoleAssignment> result =
                AddedAssignments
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
            AddedAssignments.Add(assignment);

            return Task.CompletedTask;
        }
    }

    // ==========================================
    // 10. Fake Unit of Work
    // ==========================================

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }

        public bool ThrowValidationError { get; set; }

        public Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            SaveCount++;

            if (ThrowValidationError)
            {
                throw new ValidationException(
                    "This role is already assigned to the account.");
            }

            return Task.FromResult(1);
        }
    }
}
