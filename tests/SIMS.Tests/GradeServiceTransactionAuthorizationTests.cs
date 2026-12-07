
using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;
using SIMS.Domain.Grading;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeServiceTransactionAuthorizationTests
{
    // ==========================================
    // 1. GENERIC TEST PROXY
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
                    "Test proxy is not configured.");
            }

            return Handler(method, args);
        }
    }

    private static T CreateProxy<T>(
        Func<MethodInfo, object?[]?, object?> handler)
        where T : class
    {
        var instance =
            DispatchProxy.Create<T, TestProxy>();

        ((TestProxy)(object)instance).Handler =
            handler;

        return instance;
    }

    private static object? Unexpected(
        MethodInfo method,
        object?[]? args)
    {
        throw new InvalidOperationException(
            "Unexpected call: " + method.Name);
    }

    // ==========================================
    // 2. TEST FIXTURE
    // ==========================================

    private sealed class Fixture
    {
        private readonly int _authenticatedUserId;
        private readonly bool _isAuthenticated;
        private readonly string _role;
        private readonly string[] _permissions;
        private readonly bool _lecturerAssigned;

        public int TransactionCalls { get; private set; }
        public int SaveCalls { get; private set; }
        public int UpdateSheetCalls { get; private set; }
        public int OwnershipCalls { get; private set; }

        public GradeService Service { get; }

        public Fixture(
            int authenticatedUserId = 10,
            bool isAuthenticated = true,
            string role = "Administrator",
            string[]? permissions = null,
            bool lecturerAssigned = false)
        {
            _authenticatedUserId =
                authenticatedUserId;

            _isAuthenticated =
                isAuthenticated;

            _role = role;

            _permissions =
                permissions ?? Array.Empty<string>();

            _lecturerAssigned =
                lecturerAssigned;

            // ==================================
            // A. GRADE REPOSITORY
            // ==================================

            var gradeRepository =
                CreateProxy<IGradeRepository>(
                    (method, args) =>
                    {
                        if (method.Name ==
                            "GetSheetByIdAsync")
                        {
                            GradeSheet? sheet =
                                new GradeSheet
                                {
                                    GradeSheetId = 100,
                                    SectionId = 20,
                                    Status =
                                        GradeSheetWorkflow.Draft,
                                    RowVersion =
                                        new byte[8]
                                };

                            return Task.FromResult(sheet);
                        }

                        if (method.Name == "UpdateSheet")
                        {
                            UpdateSheetCalls++;
                            return null;
                        }

                        return Unexpected(method, args);
                    });

            // ==================================
            // B. UNIT OF WORK
            // ==================================

            var unitOfWork =
                CreateProxy<IUnitOfWork>(
                    (method, args) =>
                    {
                        if (method.Name ==
                            "SaveChangesAsync")
                        {
                            SaveCalls++;

                            return Task.FromResult(1);
                        }

                        return Unexpected(method, args);
                    });

            // ==================================
            // C. TRANSACTION
            // ==================================

            // The fake invokes the actual
            // transaction callback.
            //
            // It does not open a SQL transaction.
            // It is used to verify that rejected
            // requests never reach SaveChanges.

            var transaction =
                CreateProxy<IGradeTransaction>(
                    (method, args) =>
                    {
                        if (method.Name != "ExecuteAsync")
                        {
                            return Unexpected(
                                method, args);
                        }

                        TransactionCalls++;

                        if (args == null ||
                            args.Length < 2)
                        {
                            throw new InvalidOperationException(
                                "Invalid transaction arguments.");
                        }

                        if (args[1] is not
                            Func<CancellationToken, Task<bool>>
                                action)
                        {
                            throw new InvalidOperationException(
                                "Expected a boolean transaction.");
                        }

                        var cancellationToken =
                            args.Length >= 3 &&
                            args[2] is CancellationToken ct
                                ? ct
                                : CancellationToken.None;

                        return action(cancellationToken);
                    });

            // ==================================
            // D. READINESS REPOSITORY
            // ==================================

            var readinessRepository =
                CreateProxy<
                    IGradeSheetSubmissionReadinessRepository>(
                    Unexpected);

            // ==================================
            // E. APPROVAL REPOSITORY
            // ==================================

            var approvalRepository =
                CreateProxy<
                    IGradeApprovalRecordRepository>(
                    Unexpected);

            // ==================================
            // F. AUTHORIZATION CONTEXT PROVIDER
            // ==================================

            var contextProvider =
                CreateProxy<
                    IGradeAuthorizationContextProvider>(
                    (method, args) =>
                    {
                        if (method.Name !=
                            "GetCurrentAsync")
                        {
                            return Unexpected(
                                method, args);
                        }

                        var context =
                            new GradeAuthorizationContext(
                                _authenticatedUserId,
                                _isAuthenticated,
                                new[] { _role },
                                _permissions);

                        return Task.FromResult(context);
                    });

            // ==================================
            // G. OWNERSHIP REPOSITORY
            // ==================================

            var ownershipRepository =
                CreateProxy<IGradeOwnershipRepository>(
                    (method, args) =>
                    {
                        if (method.Name ==
                            "IsLecturerAssignedToGradeSheetAsync")
                        {
                            OwnershipCalls++;

                            return Task.FromResult(
                                _lecturerAssigned);
                        }

                        return Unexpected(method, args);
                    });

            var operationAuthorization =
                new GradeOperationAuthorizationService(
                    ownershipRepository);

            // ==================================
            // H. PRODUCTION CONSTRUCTOR
            // ==================================

            // Use the seven-dependency
            // constructor, not a legacy one.

            Service = new GradeService(
                gradeRepository,
                unitOfWork,
                transaction,
                readinessRepository,
                approvalRepository,
                contextProvider,
                operationAuthorization);
        }
    }

    // ==========================================
    // 3. SUBMISSION REQUEST
    // ==========================================

    private static ChangeGradeSheetStatusRequest
        CreateSubmitRequest()
    {
        return new ChangeGradeSheetStatusRequest
        {
            GradeSheetId = 100,
            Status = GradeSheetWorkflow.Submitted,
            RowVersion = new byte[8]
        };
    }

    // ==========================================
    // 4. ASSERT NO CHANGES
    // ==========================================

    private static void AssertNoWrite(Fixture fixture)
    {
        Assert.Equal(1, fixture.TransactionCalls);
        Assert.Equal(0, fixture.SaveCalls);
        Assert.Equal(0, fixture.UpdateSheetCalls);
    }

    // ==========================================
    // TC01: ANONYMOUS USER DENIED
    // ==========================================

    [Fact]
    public async Task AnonymousUser_CannotSubmit()
    {
        var fixture = new Fixture(
            isAuthenticated: false,
            permissions: new[]
            {
                GradePermissions.Submit
            });

        await Assert.ThrowsAsync<
            UnauthorizedAccessException>(
            () => fixture.Service.ChangeSheetStatusAsync(
                CreateSubmitRequest(),
                performedByUserId: 10));

        AssertNoWrite(fixture);
    }

    // ==========================================
    // TC02: ACTOR ID DOES NOT MATCH
    // ==========================================

    [Fact]
    public async Task ForgedActorId_CannotSubmit()
    {
        var fixture = new Fixture(
            authenticatedUserId: 10,
            permissions: new[]
            {
                GradePermissions.Submit
            });

        await Assert.ThrowsAsync<
            UnauthorizedAccessException>(
            () => fixture.Service.ChangeSheetStatusAsync(
                CreateSubmitRequest(),
                performedByUserId: 99));

        AssertNoWrite(fixture);
    }

    // ==========================================
    // TC03: STUDENT DENIED
    // ==========================================

    [Fact]
    public async Task Student_CannotSubmit()
    {
        var fixture = new Fixture(
            role: "Student",
            permissions: new[]
            {
                GradePermissions.Submit
            });

        await Assert.ThrowsAsync<
            UnauthorizedAccessException>(
            () => fixture.Service.ChangeSheetStatusAsync(
                CreateSubmitRequest(),
                performedByUserId: 10));

        AssertNoWrite(fixture);
    }

    // ==========================================
    // TC04: UNASSIGNED LECTURER DENIED
    // ==========================================

    [Fact]
    public async Task UnassignedLecturer_CannotSubmit()
    {
        var fixture = new Fixture(
            role: "Lecturer",
            permissions: new[]
            {
                GradePermissions.Submit
            },
            lecturerAssigned: false);

        await Assert.ThrowsAsync<
            UnauthorizedAccessException>(
            () => fixture.Service.ChangeSheetStatusAsync(
                CreateSubmitRequest(),
                performedByUserId: 10));

        Assert.Equal(1, fixture.OwnershipCalls);
        AssertNoWrite(fixture);
    }

    // ==========================================
    // TC05: ADMIN WITHOUT PERMISSION
    // ==========================================

    [Fact]
    public async Task AdminWithoutPermission_CannotSubmit()
    {
        var fixture = new Fixture(
            role: "Administrator",
            permissions: Array.Empty<string>());

        await Assert.ThrowsAsync<
            UnauthorizedAccessException>(
            () => fixture.Service.ChangeSheetStatusAsync(
                CreateSubmitRequest(),
                performedByUserId: 10));

        AssertNoWrite(fixture);
    }
}
