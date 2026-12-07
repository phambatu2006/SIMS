
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Contracts.Accounts;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Security;
using SIMS.Application.Services;
using SIMS.Domain.IdentityAcademic;

using Xunit;

namespace SIMS.Tests;

public sealed class UserAccountServiceTests
{
    // ==========================================
    // 1. Test Data
    // ==========================================

    private static CreateUserAccountRequest CreateRequest(
        string username)
    {
        return new CreateUserAccountRequest
        {
            Username = username,
            Password = "TestPassword123!",
            ConfirmPassword = "TestPassword123!",
            Status = "Active"
        };
    }

    // ==========================================
    // 2. Create Test Fixture
    // ==========================================

    private static (
        UserAccountService Service,
        FakeUserAccountRepository Repository,
        FakeUnitOfWork UnitOfWork)
        CreateFixture()
    {
        var repository = new FakeUserAccountRepository();

        var unitOfWork = new FakeUnitOfWork();

        var passwordHasher =
            DispatchProxy.Create<
                IPasswordHasher,
                FakePasswordHasherProxy>();

        var service = new UserAccountService(
            repository,
            passwordHasher,
            unitOfWork);

        return (service, repository, unitOfWork);
    }

    // ==========================================
    // TC01 - SecurityStamp Is Generated
    // ==========================================

    [Fact]
    public async Task CreateAsync_ValidRequest_GeneratesSecurityStamp()
    {
        var fixture = CreateFixture();

        var request = CreateRequest("test.student01");

        await fixture.Service.CreateAsync(request);

        var account = Assert.Single(
            fixture.Repository.Accounts);

        Assert.False(
            string.IsNullOrWhiteSpace(
                account.SecurityStamp));

        Assert.True(
            Guid.TryParseExact(
                account.SecurityStamp,
                "D",
                out _));

        Assert.Equal(
            36,
            account.SecurityStamp.Length);

        Assert.Equal(
            1,
            fixture.UnitOfWork.SaveCount);
    }

    // ==========================================
    // TC02 - Different Accounts Have
    // Different SecurityStamps
    // ==========================================

    [Fact]
    public async Task CreateAsync_TwoAccounts_HaveDifferentSecurityStamps()
    {
        var fixture = CreateFixture();

        await fixture.Service.CreateAsync(
            CreateRequest("test.student01"));

        await fixture.Service.CreateAsync(
            CreateRequest("test.student02"));

        Assert.Equal(
            2,
            fixture.Repository.Accounts.Count);

        var first =
            fixture.Repository.Accounts[0];

        var second =
            fixture.Repository.Accounts[1];

        Assert.NotEqual(
            first.SecurityStamp,
            second.SecurityStamp);

        Assert.True(
            Guid.TryParse(
                first.SecurityStamp,
                out _));

        Assert.True(
            Guid.TryParse(
                second.SecurityStamp,
                out _));

        Assert.Equal(
            2,
            fixture.UnitOfWork.SaveCount);
    }

    // ==========================================
    // TC03 - PasswordHash And SecurityStamp
    // Are Prepared Before Saving
    // ==========================================

    [Fact]
    public async Task CreateAsync_ValidRequest_PreparesSecureAccount()
    {
        var fixture = CreateFixture();

        var request = CreateRequest("test.student03");

        await fixture.Service.CreateAsync(request);

        var account = Assert.Single(
            fixture.Repository.Accounts);

        Assert.Equal(
            "test.student03",
            account.Username);

        Assert.Equal(
            "hashed::TestPassword123!",
            account.PasswordHash);

        Assert.NotEqual(
            request.Password,
            account.PasswordHash);

        Assert.True(
            Guid.TryParse(
                account.SecurityStamp,
                out _));

        Assert.Equal(
            "Active",
            account.Status);

        Assert.False(account.IsLocked);

        Assert.Equal(
            1,
            fixture.UnitOfWork.SaveCount);
    }

    // ==========================================
    // TC04 - DTO Must Not Expose
    // Sensitive Authentication Data
    // ==========================================

    [Fact]
    public async Task CreateAsync_Result_DoesNotExposeSensitiveProperties()
    {
        var fixture = CreateFixture();

        var request = CreateRequest("test.student04");

        var result =
            await fixture.Service.CreateAsync(request);

        Assert.NotNull(result);

        Assert.Equal(
            "test.student04",
            result.Username);

        var resultType = result.GetType();

        Assert.Null(
            resultType.GetProperty(
                "SecurityStamp"));

        Assert.Null(
            resultType.GetProperty(
                "PasswordHash"));

        Assert.Null(
            resultType.GetProperty(
                "Password"));
    }

    // ==========================================
    // 3. Fake User Account Repository
    // ==========================================

    private sealed class FakeUserAccountRepository
        : IUserAccountRepository
    {
        public List<UserAccount> Accounts { get; }
            = new();

        public Task<UserAccount?> GetByIdAsync(
            int userId,
            CancellationToken cancellationToken = default)
        {
            var account = Accounts.FirstOrDefault(
                a => a.UserId == userId);

            return Task.FromResult(account);
        }

        public Task<UserAccount?> GetByUsernameAsync(
            string username,
            CancellationToken cancellationToken = default)
        {
            var account = Accounts.FirstOrDefault(
                a => string.Equals(
                    a.Username,
                    username,
                    StringComparison.OrdinalIgnoreCase));

            return Task.FromResult(account);
        }

        public Task<IReadOnlyList<UserAccount>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<UserAccount> result =
                Accounts.ToList();

            return Task.FromResult(result);
        }

        public Task AddAsync(
            UserAccount account,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(account);

            // Simulate a database-generated ID.
            account.UserId = Accounts.Count + 1;

            Accounts.Add(account);

            return Task.CompletedTask;
        }
    }

    // ==========================================
    // 4. Fake Unit Of Work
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

    // ==========================================
    // 5. Fake Password Hasher
    // ==========================================

    public class FakePasswordHasherProxy : DispatchProxy
    {
        protected override object? Invoke(
            MethodInfo? targetMethod,
            object?[]? args)
        {
            if (targetMethod?.Name == "HashPassword")
            {
                var password =
                    args?[0] as string;

                if (password == null)
                {
                    throw new ArgumentNullException(
                        nameof(password));
                }

                // Test-only fake hash.
                return "hashed::" + password;
            }

            throw new NotSupportedException(
                "Unexpected password hasher operation: " +
                targetMethod?.Name);
        }
    }
}
