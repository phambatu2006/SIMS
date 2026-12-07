
using System;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Threading.Tasks;

using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeServiceApprovalValidationTests
{
    // ==========================================
    // 1. TEST DEPENDENCY PROXY
    // ==========================================

    // These tests check input validation only.
    // They must never call repositories or SQL.

    public class UnexpectedCallProxy : DispatchProxy
    {
        protected override object? Invoke(
            MethodInfo? targetMethod,
            object?[]? args)
        {
            throw new InvalidOperationException(
                "Unexpected dependency call in " +
                "approval validation test.");
        }
    }

    private static T CreateStub<T>()
        where T : class
    {
        return DispatchProxy.Create<
            T,
            UnexpectedCallProxy>();
    }

    // ==========================================
    // 2. CREATE GRADE SERVICE
    // ==========================================

    private static GradeService CreateService()
    {
        return new GradeService(
            CreateStub<IGradeRepository>(),
            CreateStub<IUnitOfWork>(),
            CreateStub<IGradeTransaction>());
    }

    // ==========================================
    // 3. CREATE VALID REQUEST
    // ==========================================

    private static GradeApprovalDecisionRequest
        CreateValidRequest()
    {
        return new GradeApprovalDecisionRequest
        {
            GradeSheetId = 1,

            Decision = "Approved",

            Reason = "Grades verified.",

            RowVersion = new byte[8]
        };
    }

    // ==========================================
    // TC01: NULL REQUEST
    // ==========================================

    [Fact]
    public async Task NullRequest_IsRejected()
    {
        var service = CreateService();

        await Assert.ThrowsAsync<
            ArgumentNullException>(
            () => service.DecideApprovalAsync(
                null!,
                1));
    }

    // ==========================================
    // TC02: INVALID GRADE SHEET ID
    // ==========================================

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task InvalidGradeSheetId_IsRejected(
        int gradeSheetId)
    {
        var service = CreateService();

        var request = CreateValidRequest();

        request.GradeSheetId = gradeSheetId;

        await Assert.ThrowsAsync<
            ValidationException>(
            () => service.DecideApprovalAsync(
                request,
                1));
    }

    // ==========================================
    // TC03: INVALID DECISION
    // ==========================================

    [Theory]
    [InlineData("")]
    [InlineData("Rejected")]
    [InlineData("Published")]
    public async Task InvalidDecision_IsRejected(
        string decision)
    {
        var service = CreateService();

        var request = CreateValidRequest();

        request.Decision = decision;

        await Assert.ThrowsAsync<
            ValidationException>(
            () => service.DecideApprovalAsync(
                request,
                1));
    }

    // ==========================================
    // TC04: RETURNED WITHOUT REASON
    // ==========================================

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ReturnedWithoutReason_IsRejected(
        string? reason)
    {
        var service = CreateService();

        var request = CreateValidRequest();

        request.Decision = "Returned";

        request.Reason = reason;

        await Assert.ThrowsAsync<
            ValidationException>(
            () => service.DecideApprovalAsync(
                request,
                1));
    }

    // ==========================================
    // TC05: INVALID ROWVERSION
    // ==========================================

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(9)]
    public async Task InvalidRowVersion_IsRejected(
        int length)
    {
        var service = CreateService();

        var request = CreateValidRequest();

        request.RowVersion = new byte[length];

        await Assert.ThrowsAsync<
            ValidationException>(
            () => service.DecideApprovalAsync(
                request,
                1));
    }

    // ==========================================
    // TC06: INVALID ACTING USER
    // ==========================================

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task InvalidUserId_IsRejected(
        int userId)
    {
        var service = CreateService();

        var request = CreateValidRequest();

        await Assert.ThrowsAsync<
            ValidationException>(
            () => service.DecideApprovalAsync(
                request,
                userId));
    }

    // ==========================================
    // TC07: APPROVAL REPOSITORY MISSING
    // ==========================================

    [Fact]
    public async Task MissingApprovalRepository_IsRejected()
    {
        // The legacy 3-argument constructor
        // deliberately has no approval repository.

        var service = CreateService();

        var request = CreateValidRequest();

        await Assert.ThrowsAsync<
            NotSupportedException>(
            () => service.DecideApprovalAsync(
                request,
                1));
    }

    // ==========================================
    // TC08: VALID RETURN REQUEST BUT
    // APPROVAL REPOSITORY MISSING
    // ==========================================

    [Fact]
    public async Task ValidReturnWithoutRepository_IsRejected()
    {
        var service = CreateService();

        var request = CreateValidRequest();

        request.Decision = "Returned";

        request.Reason =
            "Some scores need correction.";

        await Assert.ThrowsAsync<
            NotSupportedException>(
            () => service.DecideApprovalAsync(
                request,
                1));
    }
}
