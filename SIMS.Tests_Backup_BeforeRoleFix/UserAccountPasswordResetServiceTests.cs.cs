
using System;
using System.ComponentModel.DataAnnotations;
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

public sealed class UserAccountPasswordResetServiceTests
{
    private const string OldStamp =
        "11111111-1111-1111-1111-111111111111";

    private const string OldHash = "old-password-hash";

    // ==========================================
    // 1. Test Data
    // ==========================================

    private static UserAccount CreateAccount()
    {
        return new UserAccount
        {
            UserId = 1,
            Username = "test.student",
            PasswordHash = OldHash,
            SecurityStamp = OldStamp,
            Status = "Active",
            IsLocked = false
        };
    }

    private static ResetUserAccountPasswordRequest
        CreateValidRequest()
    {
        return new ResetUserAccountPasswordRequest
        {
            UserId = 1,
            NewPassword = "NewPassword123!",
            ConfirmPassword = "NewPassword123!"
        };
    }

    // ==========================================
    // 2. Create Test Service
    // ==========================================

    private static (
        UserAccountPasswordResetService Service,
        FakeStatusRepository Repository,
        FakeUnitOfWork UnitOfWork,
        UserAccount Account)
        CreateFixture()
    {
        var account = CreateAccount();

        var repository = new FakeStatusRepository
        {
            Account = account
        };

        var unitOfWork = new FakeUnitOfWork();

        var passwordHasher =
            DispatchProxy.Create<
                IPasswordHasher,
                FakePasswordHasherProxy>();

        var service =
            new UserAccountPasswordResetService(
                repository,
                passwordHasher,
                unitOfWork);

        return (
            service,
            repository,
            unitOfWork,
            account);
    }

    // ==========================================
    // TC01 - Password Hash Updated
    // ==========================================

    [Fact]
    public async Task ResetPassword_ValidRequest_UpdatesPasswordHash()
    {
        var fixture = CreateFixture();

        var request = CreateValidRequest();

        await fixture.Service.ResetPasswordAsync(request);

        Assert.NotEqual(
            OldHash,
            fixture.Account.PasswordHash);

        Assert.Equal(
            "hashed::NewPassword123!",
            fixture.Account.PasswordHash);

        Assert.Equal(
            1,
            fixture.UnitOfWork.SaveCount);
    }

    // ==========================================
    // TC02 - SecurityStamp Rotated
    // ==========================================

    [Fact]
    public async Task ResetPassword_ValidRequest_RotatesSecurityStamp()
    {
        var fixture = CreateFixture();

        var request = CreateValidRequest();

        await fixture.Service.ResetPasswordAsync(request);

        Assert.NotEqual(
            OldStamp,
            fixture.Account.SecurityStamp);

        Assert.True(
            Guid.TryParse(
                fixture.Account.SecurityStamp,
                out _));

        Assert.Equal(
            36,
            fixture.Account.SecurityStamp.Length);

        Assert.Equal(
            1,
            fixture.UnitOfWork.SaveCount);
    }

    // ==========================================
    // TC03 - Other Account Data Preserved
    // ==========================================

    [Fact]
    public async Task ResetPassword_ValidRequest_PreservesAccountData()
    {
        var fixture = CreateFixture();

        var oldUsername = fixture.Account.Username;
        var oldStatus = fixture.Account.Status;
        var oldIsLocked = fixture.Account.IsLocked;
        var oldUserId = fixture.Account.UserId;

        var request = CreateValidRequest();

        await fixture.Service.ResetPasswordAsync(request);

        Assert.Equal(
            oldUserId,
            fixture.Account.UserId);

        Assert.Equal(
            oldUsername,
            fixture.Account.Username);

        Assert.Equal(
            oldStatus,
            fixture.Account.Status);

        Assert.Equal(
            oldIsLocked,
            fixture.Account.IsLocked);

        Assert.Equal(
            1,
            fixture.UnitOfWork.SaveCount);
    }

    // ==========================================
    // TC04 - Invalid Password
    // ==========================================

    [Fact]
    public async Task ResetPassword_ShortPassword_RejectsRequest()
    {
        var fixture = CreateFixture();

        var request = CreateValidRequest();

        request.NewPassword = "123";
        request.ConfirmPassword = "123";

        await Assert.ThrowsAsync<ValidationException>(
            () => fixture.Service.ResetPasswordAsync(request));

        Assert.Equal(
            OldHash,
            fixture.Account.PasswordHash);

        Assert.Equal(
            OldStamp,
            fixture.Account.SecurityStamp);

        Assert.Equal(
            0,
            fixture.UnitOfWork.SaveCount);
    }

    // ==========================================
    // TC05 - Confirmation Mismatch
    // ==========================================

    [Fact]
    public async Task ResetPassword_MismatchedConfirmation_RejectsRequest()
    {
        var fixture = CreateFixture();

        var request = CreateValidRequest();

        request.ConfirmPassword = "DifferentPassword123!";

        await Assert.ThrowsAsync<ValidationException>(
            () => fixture.Service.ResetPasswordAsync(request));

        Assert.Equal(
            OldHash,
            fixture.Account.PasswordHash);

        Assert.Equal(
            OldStamp,
            fixture.Account.SecurityStamp);

        Assert.Equal(
            0,
            fixture.UnitOfWork.SaveCount);
    }

    // ==========================================
    // TC06 - User Not Found
    // ==========================================

    [Fact]
    public async Task ResetPassword_UserNotFound_RejectsRequest()
    {
        var fixture = CreateFixture();

        fixture.Repository.Account = null;

        var request = CreateValidRequest();

        await Assert.ThrowsAsync<ValidationException>(
            () => fixture.Service.ResetPasswordAsync(request));

        Assert.Equal(
            0,
            fixture.UnitOfWork.SaveCount);
    }

    // ==========================================
    // TC07 - Database Save Failure
    // ==========================================

    [Fact]
    public async Task ResetPassword_SaveFails_PropagatesException()
    {
        var fixture = CreateFixture();

        fixture.UnitOfWork.ShouldThrow = true;

        var request = CreateValidRequest();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Service.ResetPasswordAsync(request));

        Assert.Equal(
            1,
            fixture.UnitOfWork.SaveCount);
    }

    // ==========================================
    // 3. Fake Status Repository
    // ==========================================

    private sealed class FakeStatusRepository
        : IUserAccountStatusRepository
    {
        public UserAccount? Account { get; set; }

        public Task<UserAccount?> GetTrackedByIdAsync(
            int userId,
            CancellationToken cancellationToken = default)
        {
            var result =
                Account?.UserId == userId
                    ? Account
                    : null;

            return Task.FromResult(result);
        }

        public Task<bool> IsActiveAdministratorAsync(
            int userId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(false);
        }

        public Task<int> CountActiveAdministratorsAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(0);
        }
    }

    // ==========================================
    // 4. Fake Unit of Work
    // ==========================================

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }

        public bool ShouldThrow { get; set; }

        public Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            SaveCount++;

            if (ShouldThrow)
            {
                throw new InvalidOperationException(
                    "Simulated database save failure.");
            }

            return Task.FromResult(1);
        }
    }

    // ==========================================
    // 5. Fake Password Hasher
    // ==========================================

    // DispatchProxy lets this test use the
    // existing IPasswordHasher interface without
    // changing the production implementation.

    public class FakePasswordHasherProxy : DispatchProxy
    {
        protected override object? Invoke(
            MethodInfo? targetMethod,
            object?[]? args)
        {
            if (targetMethod?.Name == "HashPassword")
            {
                var password = args?[0] as string;

                if (password == null)
                {
                    throw new ArgumentNullException(
                        nameof(password));
                }

                return "hashed::" + password;
            }

            throw new NotSupportedException(
                "Unexpected password hasher operation: " +
                targetMethod?.Name);
        }
    }
}
