
using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;
using SIMS.Domain.Grading;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeServiceApprovalWorkflowTests
{
    // ==========================================
    // 1. DISPATCH PROXY
    // ==========================================

    public class TestProxy : DispatchProxy
    {
        public Func<MethodInfo, object?[]?, object?>?
            Handler
        { get; set; }

        protected override object? Invoke(
            MethodInfo? targetMethod,
            object?[]? args)
        {
            if (targetMethod == null || Handler == null)
            {
                throw new InvalidOperationException(
                    "Test proxy is not configured.");
            }

            return Handler(targetMethod, args);
        }
    }

    private static T CreateProxy<T>(
        Func<MethodInfo, object?[]?, object?>
            handler)
        where T : class
    {
        var instance =
            DispatchProxy.Create<T, TestProxy>();

        ((TestProxy)(object)instance).Handler =
            handler;

        return instance;
    }

    // ==========================================
    // 2. TEST FIXTURE
    // ==========================================

    private sealed class ApprovalFixture
    {
        public GradeSheet Sheet { get; }

        public GradeService Service { get; }

        public ApprovalRecord? SavedApproval { get; private set; }

        public int SaveCount { get; private set; }

        public int UpdateCount { get; private set; }

        public bool UserExists { get; set; } = true;

        public ApprovalFixture()
        {
            Sheet = new GradeSheet
            {
                GradeSheetId = 1,
                SectionId = 1,
                Status = "Submitted",
                SubmittedAt = DateTime.UtcNow,
                RowVersion = new byte[]
                {
                    1, 2, 3, 4,
                    5, 6, 7, 8
                }
            };

            // ----------------------------------
            // Grade Repository
            // ----------------------------------

            var repository =
                CreateProxy<IGradeRepository>(
                    (method, args) =>
                    {
                        switch (method.Name)
                        {
                            case "GetSheetByIdAsync":
                                return Task.FromResult<
                                    GradeSheet?>(Sheet);

                            case "UserAccountExistsAsync":
                                return Task.FromResult(
                                    UserExists);

                            case "UpdateSheet":
                                UpdateCount++;
                                return null;

                            default:
                                throw new InvalidOperationException(
                                    "Unexpected GradeRepository " +
                                    "method: " + method.Name);
                        }
                    });

            // ----------------------------------
            // Unit Of Work
            // ----------------------------------

            var unitOfWork =
                CreateProxy<IUnitOfWork>(
                    (method, args) =>
                    {
                        if (method.Name !=
                            "SaveChangesAsync")
                        {
                            throw new InvalidOperationException(
                                "Unexpected UnitOfWork " +
                                "method: " + method.Name);
                        }

                        SaveCount++;

                        // Support Task and Task<int>.
                        if (method.ReturnType ==
                            typeof(Task))
                        {
                            return Task.CompletedTask;
                        }

                        if (method.ReturnType ==
                            typeof(Task<int>))
                        {
                            return Task.FromResult(1);
                        }

                        throw new InvalidOperationException(
                            "Unexpected SaveChangesAsync " +
                            "return type.");
                    });

            // ----------------------------------
            // Grade Transaction
            // ----------------------------------

            var transaction =
                CreateProxy<IGradeTransaction>(
                    (method, args) =>
                    {
                        if (method.Name != "ExecuteAsync")
                        {
                            throw new InvalidOperationException(
                                "Unexpected transaction method.");
                        }

                        var callback = args?
                            .OfType<Delegate>()
                            .FirstOrDefault();

                        if (callback == null)
                        {
                            throw new InvalidOperationException(
                                "Transaction callback missing.");
                        }

                        // Executes the service callback.
                        // This is NOT a real SQL transaction.

                        return callback.DynamicInvoke(
                            CancellationToken.None);
                    });

            // ----------------------------------
            // Submission Readiness Repository
            // ----------------------------------

            // Approval does not require another
            // submission-readiness check.

            var readinessRepository =
                CreateProxy<
                    IGradeSheetSubmissionReadinessRepository>(
                    (method, args) =>
                    {
                        throw new InvalidOperationException(
                            "Readiness repository must not " +
                            "be called during approval.");
                    });

            // ----------------------------------
            // Approval Record Repository
            // ----------------------------------

            var approvalRepository =
                CreateProxy<IGradeApprovalRecordRepository>(
                    (method, args) =>
                    {
                        if (method.Name != "AddAsync")
                        {
                            throw new InvalidOperationException(
                                "Unexpected ApprovalRepository " +
                                "method: " + method.Name);
                        }

                        SavedApproval =
                            args?[0] as ApprovalRecord;

                        return Task.CompletedTask;
                    });

            // ----------------------------------
            // Create Actual GradeService
            // ----------------------------------

            Service = new GradeService(
                repository,
                unitOfWork,
                transaction,
                readinessRepository,
                approvalRepository);
        }

        public GradeApprovalDecisionRequest
            CreateRequest(
                string decision,
                string? reason = null)
        {
            return new GradeApprovalDecisionRequest
            {
                GradeSheetId = Sheet.GradeSheetId,
                Decision = decision,
                Reason = reason,
                RowVersion =
                    Sheet.RowVersion.ToArray()
            };
        }
    }

    // ==========================================
    // TC01: APPROVE SUBMITTED SHEET
    // ==========================================

    [Fact]
    public async Task SubmittedSheet_CanBeApproved()
    {
        var fixture = new ApprovalFixture();

        var request =
            fixture.CreateRequest(
                "Approved",
                "Verified successfully.");

        var result =
            await fixture.Service.DecideApprovalAsync(
                request,
                performedByUserId: 1);

        Assert.True(result);

        Assert.Equal(
            "Approved",
            fixture.Sheet.Status);

        Assert.NotNull(
            fixture.Sheet.ApprovedAt);

        Assert.Equal(
            1,
            fixture.UpdateCount);

        Assert.Equal(
            1,
            fixture.SaveCount);

        var record =
            Assert.IsType<ApprovalRecord>(
                fixture.SavedApproval);

        Assert.Equal(
            "Approved",
            record.Decision);

        Assert.Equal(
            1,
            record.GradeSheetId);

        Assert.Equal(
            1,
            record.DecidedBy);

        Assert.Equal(
            "Verified successfully.",
            record.Reason);

        Assert.Equal(
            fixture.Sheet.ApprovedAt,
            (DateTime?)record.DecidedAt);
    }

    // ==========================================
    // TC02: RETURN SUBMITTED SHEET
    // ==========================================

    [Fact]
    public async Task SubmittedSheet_CanBeReturned()
    {
        var fixture = new ApprovalFixture();

        fixture.Sheet.ApprovedAt =
            DateTime.UtcNow.AddDays(-1);

        var request =
            fixture.CreateRequest(
                "Returned",
                "  Please correct the scores.  ");

        var result =
            await fixture.Service.DecideApprovalAsync(
                request,
                performedByUserId: 1);

        Assert.True(result);

        Assert.Equal(
            "Returned",
            fixture.Sheet.Status);

        Assert.Null(
            fixture.Sheet.ApprovedAt);

        Assert.Equal(
            1,
            fixture.UpdateCount);

        Assert.Equal(
            1,
            fixture.SaveCount);

        var record =
            Assert.IsType<ApprovalRecord>(
                fixture.SavedApproval);

        Assert.Equal(
            "Returned",
            record.Decision);

        Assert.Equal(
            "Please correct the scores.",
            record.Reason);
    }

    // ==========================================
    // TC03: STALE ROWVERSION
    // ==========================================

    [Fact]
    public async Task StaleRowVersion_IsRejected()
    {
        var fixture = new ApprovalFixture();

        var request =
            fixture.CreateRequest("Approved");

        request.RowVersion = new byte[]
        {
            8, 7, 6, 5,
            4, 3, 2, 1
        };

        await Assert.ThrowsAsync<
            ValidationException>(
            () => fixture.Service.DecideApprovalAsync(
                request,
                performedByUserId: 1));

        Assert.Equal(
            "Submitted",
            fixture.Sheet.Status);

        Assert.Equal(
            0,
            fixture.UpdateCount);

        Assert.Equal(
            0,
            fixture.SaveCount);

        Assert.Null(
            fixture.SavedApproval);
    }

    // ==========================================
    // TC04: INVALID STATUS TRANSITION
    // ==========================================

    [Fact]
    public async Task DraftSheet_CannotBeApproved()
    {
        var fixture = new ApprovalFixture();

        fixture.Sheet.Status = "Draft";

        var request =
            fixture.CreateRequest("Approved");

        await Assert.ThrowsAsync<
            ValidationException>(
            () => fixture.Service.DecideApprovalAsync(
                request,
                performedByUserId: 1));

        Assert.Equal(
            "Draft",
            fixture.Sheet.Status);

        Assert.Equal(
            0,
            fixture.UpdateCount);

        Assert.Equal(
            0,
            fixture.SaveCount);

        Assert.Null(
            fixture.SavedApproval);
    }

    // ==========================================
    // TC05: ACTING USER DOES NOT EXIST
    // ==========================================

    [Fact]
    public async Task MissingUser_CannotApprove()
    {
        var fixture = new ApprovalFixture
        {
            UserExists = false
        };

        var request =
            fixture.CreateRequest("Approved");

        await Assert.ThrowsAsync<
            ValidationException>(
            () => fixture.Service.DecideApprovalAsync(
                request,
                performedByUserId: 999));

        Assert.Equal(
            "Submitted",
            fixture.Sheet.Status);

        Assert.Equal(
            0,
            fixture.UpdateCount);

        Assert.Equal(
            0,
            fixture.SaveCount);

        Assert.Null(
            fixture.SavedApproval);
    }
}
