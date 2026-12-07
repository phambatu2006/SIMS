
using System;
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

public sealed class GradeServiceApprovalFailureTests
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
            MethodInfo? method,
            object?[]? args)
        {
            if (method == null || Handler == null)
            {
                throw new InvalidOperationException(
                    "Test dependency is not configured.");
            }

            return Handler(method, args);
        }
    }

    private static T CreateProxy<T>(
        Func<MethodInfo, object?[]?, object?> handler)
        where T : class
    {
        var proxy = DispatchProxy.Create<T, TestProxy>();

        ((TestProxy)(object)proxy).Handler = handler;

        return proxy;
    }

    // ==========================================
    // 2. TEST FIXTURE
    // ==========================================

    private sealed class ApprovalFixture
    {
        public GradeSheet Sheet { get; }

        public GradeService Service { get; }

        public bool SheetExists { get; set; } = true;

        public bool FailApprovalInsert { get; set; }

        public bool FailSaveChanges { get; set; }

        public int UpdateCount { get; private set; }

        public int ApprovalAddCount { get; private set; }

        public int SaveCount { get; private set; }

        public int TransactionCount { get; private set; }

        public bool TransactionCompleted { get; private set; }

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
                    1, 2, 3, 4, 5, 6, 7, 8
                }
            };

            // ----------------------------------
            // Grade Repository
            // ----------------------------------

            var gradeRepository =
                CreateProxy<IGradeRepository>(
                    (method, args) =>
                    {
                        switch (method.Name)
                        {
                            case "GetSheetByIdAsync":
                                return Task.FromResult<
                                    GradeSheet?>(
                                        SheetExists ? Sheet : null);

                            case "UserAccountExistsAsync":
                                return Task.FromResult(true);

                            case "UpdateSheet":
                                UpdateCount++;
                                return null;

                            default:
                                throw new InvalidOperationException(
                                    "Unexpected GradeRepository call: " +
                                    method.Name);
                        }
                    });

            // ----------------------------------
            // Unit of Work
            // ----------------------------------

            var unitOfWork =
                CreateProxy<IUnitOfWork>(
                    (method, args) =>
                    {
                        if (method.Name !=
                            "SaveChangesAsync")
                        {
                            throw new InvalidOperationException(
                                "Unexpected UnitOfWork call.");
                        }

                        SaveCount++;

                        if (FailSaveChanges)
                        {
                            if (method.ReturnType ==
                                typeof(Task<int>))
                            {
                                return Task.FromException<int>(
                                    new InvalidOperationException(
                                        "Simulated SaveChanges failure."));
                            }

                            return Task.FromException(
                                new InvalidOperationException(
                                    "Simulated SaveChanges failure."));
                        }

                        if (method.ReturnType ==
                            typeof(Task<int>))
                        {
                            return Task.FromResult(1);
                        }

                        if (method.ReturnType ==
                            typeof(Task))
                        {
                            return Task.CompletedTask;
                        }

                        throw new InvalidOperationException(
                            "Unexpected SaveChanges return type.");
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
                                "Unexpected transaction call.");
                        }

                        TransactionCount++;

                        var callback = args?
                            .OfType<Delegate>()
                            .FirstOrDefault();

                        if (callback == null)
                        {
                            throw new InvalidOperationException(
                                "Transaction callback missing.");
                        }

                        return ExecuteCallbackAsync(callback);
                    });

            // ----------------------------------
            // Readiness Repository
            // ----------------------------------

            var readiness =
                CreateProxy<
                    IGradeSheetSubmissionReadinessRepository>(
                    (method, args) =>
                    {
                        throw new InvalidOperationException(
                            "Submission readiness must not " +
                            "be checked during approval.");
                    });

            // ----------------------------------
            // Approval Repository
            // ----------------------------------

            var approvalRepository =
                CreateProxy<IGradeApprovalRecordRepository>(
                    (method, args) =>
                    {
                        if (method.Name != "AddAsync")
                        {
                            throw new InvalidOperationException(
                                "Unexpected ApprovalRepository call.");
                        }

                        ApprovalAddCount++;

                        if (FailApprovalInsert)
                        {
                            return Task.FromException(
                                new InvalidOperationException(
                                    "Simulated ApprovalRecord failure."));
                        }

                        Assert.IsType<ApprovalRecord>(
                            args?[0]);

                        return Task.CompletedTask;
                    });

            // ----------------------------------
            // Actual Grade Service
            // ----------------------------------

            Service = new GradeService(
                gradeRepository,
                unitOfWork,
                transaction,
                readiness,
                approvalRepository);
        }

        // Simulate transaction orchestration.
        // This method does not perform SQL rollback.

        private async Task<bool> ExecuteCallbackAsync(
            Delegate callback)
        {
            var result = callback.DynamicInvoke(
                CancellationToken.None);

            if (result is not Task<bool> task)
            {
                throw new InvalidOperationException(
                    "Unexpected transaction callback type.");
            }

            var completedResult = await task;

            TransactionCompleted = true;

            return completedResult;
        }

        public GradeApprovalDecisionRequest CreateRequest()
        {
            return new GradeApprovalDecisionRequest
            {
                GradeSheetId = 1,
                Decision = "Approved",
                Reason = "Grades verified.",
                RowVersion = Sheet.RowVersion.ToArray()
            };
        }
    }

    // ==========================================
    // TC01: APPROVAL INSERT FAILURE
    // ==========================================

    [Fact]
    public async Task ApprovalInsertFailure_PreventsSave()
    {
        var fixture = new ApprovalFixture
        {
            FailApprovalInsert = true
        };

        var request = fixture.CreateRequest();

        var exception =
            await Assert.ThrowsAsync<
                InvalidOperationException>(
                () => fixture.Service.DecideApprovalAsync(
                    request,
                    performedByUserId: 1));

        Assert.Contains(
            "Simulated ApprovalRecord failure",
            exception.Message);

        Assert.Equal(1, fixture.TransactionCount);

        Assert.Equal(1, fixture.UpdateCount);

        Assert.Equal(1, fixture.ApprovalAddCount);

        Assert.Equal(0, fixture.SaveCount);

        Assert.False(fixture.TransactionCompleted);
    }

    // ==========================================
    // TC02: SAVE CHANGES FAILURE
    // ==========================================

    [Fact]
    public async Task SaveChangesFailure_PropagatesError()
    {
        var fixture = new ApprovalFixture
        {
            FailSaveChanges = true
        };

        var request = fixture.CreateRequest();

        var exception =
            await Assert.ThrowsAsync<
                InvalidOperationException>(
                () => fixture.Service.DecideApprovalAsync(
                    request,
                    performedByUserId: 1));

        Assert.Contains(
            "Simulated SaveChanges failure",
            exception.Message);

        Assert.Equal(1, fixture.TransactionCount);

        Assert.Equal(1, fixture.UpdateCount);

        Assert.Equal(1, fixture.ApprovalAddCount);

        Assert.Equal(1, fixture.SaveCount);

        Assert.False(fixture.TransactionCompleted);
    }

    // ==========================================
    // TC03: GRADE SHEET NOT FOUND
    // ==========================================

    [Fact]
    public async Task MissingGradeSheet_DoesNotSave()
    {
        var fixture = new ApprovalFixture
        {
            SheetExists = false
        };

        var request = fixture.CreateRequest();

        var result =
            await fixture.Service.DecideApprovalAsync(
                request,
                performedByUserId: 1);

        Assert.False(result);

        Assert.Equal(1, fixture.TransactionCount);

        Assert.Equal(0, fixture.UpdateCount);

        Assert.Equal(0, fixture.ApprovalAddCount);

        Assert.Equal(0, fixture.SaveCount);

        Assert.True(fixture.TransactionCompleted);
    }
}
