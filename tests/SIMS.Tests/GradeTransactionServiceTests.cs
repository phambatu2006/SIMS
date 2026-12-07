
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;
using SIMS.Domain.Grading;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeTransactionServiceTests
{
    // ==========================================
    // 1. Test Data
    // ==========================================

    private static GradeSheet MakeSheet(
        string status = "Draft")
    {
        return new GradeSheet
        {
            GradeSheetId = 1,
            SectionId = 1,
            Status = status,
            RowVersion = new byte[8]
        };
    }

    private static GradeEntry MakeEntry(
        decimal? score = null,
        DateTime? updatedAt = null)
    {
        return new GradeEntry
        {
            GradeEntryId = 10,
            GradeSheetId = 1,
            EnrollmentId = 20,
            ComponentId = 30,
            Score = score,
            UpdatedAt = updatedAt
        };
    }

    private static UpdateGradeEntryScoreRequest
        MakeRequest(
            decimal? newScore = 8.5m,
            decimal? expectedScore = null,
            DateTime? expectedUpdatedAt = null)
    {
        return new UpdateGradeEntryScoreRequest
        {
            GradeEntryId = 10,
            Score = newScore,
            Reason = "Grade correction",
            ExpectedScore = expectedScore,
            ExpectedUpdatedAt = expectedUpdatedAt,
            HasExpectedSnapshot = true
        };
    }

    private static GradeService CreateService(
        FakeGradeRepository repository,
        FakeUnitOfWork unitOfWork,
        FakeGradeTransaction transaction)
    {
        repository.Transaction = transaction;
        unitOfWork.Transaction = transaction;

        return new GradeService(
            repository,
            unitOfWork,
            transaction);
    }

    // ==========================================
    // TC01: First Grade Entry
    // ==========================================

    [Fact]
    public async Task FirstScore_SavesAndCreatesHistory()
    {
        var repo = new FakeGradeRepository
        {
            Entry = MakeEntry(),
            Sheet = MakeSheet()
        };

        var uow = new FakeUnitOfWork();
        var tx = new FakeGradeTransaction();

        var service = CreateService(repo, uow, tx);

        var result = await service.UpdateScoreAsync(
            MakeRequest(),
            performedByUserId: 5);

        Assert.True(result);

        Assert.Equal(1, tx.ExecutionCount);
        Assert.Equal(1, tx.LastGradeSheetId);
        Assert.True(tx.WasCommitted);

        Assert.True(repo.EntryReadInsideLock);
        Assert.True(repo.SheetReadInsideLock);
        Assert.True(repo.EntryUpdatedInsideLock);
        Assert.True(repo.HistoryAddedInsideLock);
        Assert.True(uow.SavedInsideLock);

        Assert.Equal(8.5m, repo.Entry!.Score);
        Assert.NotNull(repo.Entry.UpdatedAt);

        Assert.Single(repo.Histories);

        var history = repo.Histories.Single();

        Assert.Equal(10L, history.GradeEntryId);
        Assert.Equal(5, history.ChangedBy);
        Assert.Null(history.OldScore);
        Assert.Equal(8.5m, history.NewScore);
        Assert.Equal("Grade correction", history.Reason);
        Assert.Equal(1, uow.SaveCount);
    }

    // ==========================================
    // TC02: Change Existing Score
    // ==========================================

    [Fact]
    public async Task ExistingScore_PreservesOldAndNewValues()
    {
        var oldUpdatedAt = new DateTime(
            2026, 11, 1, 8, 0, 0,
            DateTimeKind.Utc);

        var repo = new FakeGradeRepository
        {
            Entry = MakeEntry(7m, oldUpdatedAt),
            Sheet = MakeSheet("Returned")
        };

        var uow = new FakeUnitOfWork();
        var tx = new FakeGradeTransaction();

        var service = CreateService(repo, uow, tx);

        var result = await service.UpdateScoreAsync(
            MakeRequest(
                newScore: 9m,
                expectedScore: 7m,
                expectedUpdatedAt: oldUpdatedAt),
            performedByUserId: 5);

        Assert.True(result);
        Assert.Equal(9m, repo.Entry!.Score);

        var history = Assert.Single(repo.Histories);

        Assert.Equal(7m, history.OldScore);
        Assert.Equal(9m, history.NewScore);
        Assert.Equal(1, uow.SaveCount);
        Assert.True(tx.WasCommitted);
    }

    // ==========================================
    // TC03: Unchanged Score
    // ==========================================

    [Fact]
    public async Task UnchangedScore_DoesNotSaveOrAddHistory()
    {
        var repo = new FakeGradeRepository
        {
            Entry = MakeEntry(8.5m),
            Sheet = MakeSheet()
        };

        var uow = new FakeUnitOfWork();
        var tx = new FakeGradeTransaction();

        var service = CreateService(repo, uow, tx);

        var result = await service.UpdateScoreAsync(
            MakeRequest(
                newScore: 8.5m,
                expectedScore: 8.5m),
            performedByUserId: 5);

        Assert.True(result);
        Assert.Empty(repo.Histories);

        Assert.Equal(0, repo.UpdateCount);
        Assert.Equal(0, uow.SaveCount);
        Assert.True(tx.WasCommitted);
    }

    // ==========================================
    // TC04: Score Over 10
    // ==========================================

    [Fact]
    public async Task ScoreAboveTen_IsRejected()
    {
        var repo = new FakeGradeRepository();
        var uow = new FakeUnitOfWork();
        var tx = new FakeGradeTransaction();

        var service = CreateService(repo, uow, tx);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateScoreAsync(
                MakeRequest(newScore: 10.01m),
                performedByUserId: 5));

        Assert.Equal(0, tx.ExecutionCount);
        Assert.Equal(0, uow.SaveCount);
    }

    // ==========================================
    // TC05: Too Many Decimal Places
    // ==========================================

    [Fact]
    public async Task ThreeDecimalPlaces_IsRejected()
    {
        var repo = new FakeGradeRepository();
        var uow = new FakeUnitOfWork();
        var tx = new FakeGradeTransaction();

        var service = CreateService(repo, uow, tx);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateScoreAsync(
                MakeRequest(newScore: 8.555m),
                performedByUserId: 5));

        Assert.Equal(0, tx.ExecutionCount);
        Assert.Equal(0, uow.SaveCount);
    }

    // ==========================================
    // TC06: Whitespace Reason
    // ==========================================

    [Fact]
    public async Task WhitespaceReason_IsRejected()
    {
        var repo = new FakeGradeRepository();
        var uow = new FakeUnitOfWork();
        var tx = new FakeGradeTransaction();

        var service = CreateService(repo, uow, tx);

        var request = MakeRequest();
        request.Reason = "   ";

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateScoreAsync(
                request,
                performedByUserId: 5));

        Assert.Equal(0, tx.ExecutionCount);
        Assert.Equal(0, uow.SaveCount);
    }

    // ==========================================
    // TC07: Approved Sheet
    // ==========================================

    [Fact]
    public async Task ApprovedSheet_RejectsChanges()
    {
        var repo = new FakeGradeRepository
        {
            Entry = MakeEntry(),
            Sheet = MakeSheet("Approved")
        };

        var uow = new FakeUnitOfWork();
        var tx = new FakeGradeTransaction();

        var service = CreateService(repo, uow, tx);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateScoreAsync(
                MakeRequest(),
                performedByUserId: 5));

        Assert.Equal(1, tx.ExecutionCount);
        Assert.True(repo.SheetReadInsideLock);
        Assert.False(tx.WasCommitted);

        Assert.Empty(repo.Histories);
        Assert.Equal(0, uow.SaveCount);
    }

    // ==========================================
    // TC08: Invalid Relationships
    // ==========================================

    [Fact]
    public async Task InconsistentEntry_IsRejected()
    {
        var repo = new FakeGradeRepository
        {
            Entry = MakeEntry(),
            Sheet = MakeSheet(),
            IsConsistent = false
        };

        var uow = new FakeUnitOfWork();
        var tx = new FakeGradeTransaction();

        var service = CreateService(repo, uow, tx);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateScoreAsync(
                MakeRequest(),
                performedByUserId: 5));

        Assert.True(repo.ConsistencyCheckedInsideLock);
        Assert.False(tx.WasCommitted);
        Assert.Equal(0, uow.SaveCount);
    }

    // ==========================================
    // TC09: Stale Snapshot
    // ==========================================

    [Fact]
    public async Task StaleSnapshot_IsRejected()
    {
        var currentUpdatedAt = new DateTime(
            2026, 11, 20, 10, 0, 0,
            DateTimeKind.Utc);

        var repo = new FakeGradeRepository
        {
            Entry = MakeEntry(
                9m,
                currentUpdatedAt),
            Sheet = MakeSheet()
        };

        var uow = new FakeUnitOfWork();
        var tx = new FakeGradeTransaction();

        var service = CreateService(repo, uow, tx);

        var oldSnapshot = new DateTime(
            2026, 11, 19, 10, 0, 0,
            DateTimeKind.Utc);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateScoreAsync(
                MakeRequest(
                    newScore: 8m,
                    expectedScore: 7m,
                    expectedUpdatedAt: oldSnapshot),
                performedByUserId: 5));

        Assert.Equal(9m, repo.Entry!.Score);
        Assert.Empty(repo.Histories);

        Assert.False(tx.WasCommitted);
        Assert.Equal(0, uow.SaveCount);
    }

    // ==========================================
    // TC10: Unknown User
    // ==========================================

    [Fact]
    public async Task UnknownUser_IsRejected()
    {
        var repo = new FakeGradeRepository
        {
            Entry = MakeEntry(),
            Sheet = MakeSheet(),
            UserExists = false
        };

        var uow = new FakeUnitOfWork();
        var tx = new FakeGradeTransaction();

        var service = CreateService(repo, uow, tx);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateScoreAsync(
                MakeRequest(),
                performedByUserId: 999));

        Assert.True(repo.UserCheckedInsideLock);
        Assert.Empty(repo.Histories);

        Assert.False(tx.WasCommitted);
        Assert.Equal(0, uow.SaveCount);
    }

    // ==========================================
    // TC11: Missing Grade Entry
    // ==========================================

    [Fact]
    public async Task MissingEntry_ReturnsFalse()
    {
        var repo = new FakeGradeRepository
        {
            Entry = null
        };

        var uow = new FakeUnitOfWork();
        var tx = new FakeGradeTransaction();

        var service = CreateService(repo, uow, tx);

        var result = await service.UpdateScoreAsync(
            MakeRequest(),
            performedByUserId: 5);

        Assert.False(result);

        Assert.Equal(0, tx.ExecutionCount);
        Assert.Equal(0, uow.SaveCount);
    }

    // ==========================================
    // TC12: Save Failure
    // ==========================================

    [Fact]
    public async Task SaveFailure_DoesNotCommitTransaction()
    {
        var repo = new FakeGradeRepository
        {
            Entry = MakeEntry(),
            Sheet = MakeSheet()
        };

        var uow = new FakeUnitOfWork
        {
            ThrowOnSave = true
        };

        var tx = new FakeGradeTransaction();

        var service = CreateService(repo, uow, tx);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.UpdateScoreAsync(
                MakeRequest(),
                performedByUserId: 5));

        Assert.Equal(1, tx.ExecutionCount);
        Assert.False(tx.WasCommitted);
        Assert.Equal(1, uow.SaveCount);
        Assert.True(uow.SavedInsideLock);

        // This fake confirms that the transaction
        // did not commit. It does not simulate
        // SQL Server rolling back tracked objects.
    }

    // ==========================================
    // FAKE GRADE TRANSACTION
    // ==========================================

    private sealed class FakeGradeTransaction
        : IGradeTransaction
    {
        public bool IsInsideTransaction { get; private set; }

        public bool WasCommitted { get; private set; }

        public int ExecutionCount { get; private set; }

        public int LastGradeSheetId { get; private set; }

        public async Task<T> ExecuteAsync<T>(
            int gradeSheetId,
            Func<CancellationToken, Task<T>> action,
            CancellationToken cancellationToken = default)
        {
            ExecutionCount++;
            LastGradeSheetId = gradeSheetId;

            if (IsInsideTransaction)
            {
                throw new InvalidOperationException(
                    "Nested grade transaction detected.");
            }

            IsInsideTransaction = true;
            WasCommitted = false;

            try
            {
                var result = await action(
                    cancellationToken);

                WasCommitted = true;

                return result;
            }
            finally
            {
                IsInsideTransaction = false;
            }
        }
    }

    // ==========================================
    // FAKE UNIT OF WORK
    // ==========================================

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public FakeGradeTransaction? Transaction { get; set; }

        public bool ThrowOnSave { get; set; }

        public bool SavedInsideLock { get; private set; }

        public int SaveCount { get; private set; }

        public Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            SavedInsideLock =
                Transaction?.IsInsideTransaction == true;

            SaveCount++;

            if (ThrowOnSave)
            {
                throw new InvalidOperationException(
                    "Simulated SaveChanges failure.");
            }

            return Task.FromResult(1);
        }
    }

    // ==========================================
    // FAKE GRADE REPOSITORY
    // ==========================================

    private sealed class FakeGradeRepository
        : IGradeRepository
    {
        public FakeGradeTransaction? Transaction { get; set; }

        public GradeEntry? Entry { get; set; } =
            MakeEntry();

        public GradeSheet? Sheet { get; set; } =
            MakeSheet();

        public bool IsConsistent { get; set; } = true;

        public bool UserExists { get; set; } = true;

        public List<GradeChangeHistory> Histories
        { get; } = new();

        public int UpdateCount { get; private set; }

        public bool EntryReadInsideLock { get; private set; }

        public bool SheetReadInsideLock { get; private set; }

        public bool EntryUpdatedInsideLock { get; private set; }

        public bool HistoryAddedInsideLock { get; private set; }

        public bool ConsistencyCheckedInsideLock
        { get; private set; }

        public bool UserCheckedInsideLock
        { get; private set; }

        public Task<IReadOnlyList<GradeSheet>>
            GetAllSheetsAsync(
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<GradeSheet> result =
                Sheet == null
                    ? Array.Empty<GradeSheet>()
                    : new[] { Sheet };

            return Task.FromResult(result);
        }

        public Task<GradeSheet?> GetSheetByIdAsync(
            int gradeSheetId,
            CancellationToken cancellationToken = default)
        {
            SheetReadInsideLock =
                Transaction?.IsInsideTransaction == true;

            return Task.FromResult(
                Sheet?.GradeSheetId == gradeSheetId
                    ? Sheet
                    : null);
        }

        public Task<GradeSheet?> GetSheetBySectionIdAsync(
            int sectionId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                Sheet?.SectionId == sectionId
                    ? Sheet
                    : null);
        }

        public Task<IReadOnlyList<GradeComponent>>
            GetComponentsByCourseIdAsync(
                int courseId,
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<GradeComponent> result =
                Array.Empty<GradeComponent>();

            return Task.FromResult(result);
        }

        public Task<GradeComponent?> GetComponentByIdAsync(
            int componentId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<GradeComponent?>(null);
        }

        public Task<IReadOnlyList<GradeEntry>>
            GetEntriesBySheetIdAsync(
                int gradeSheetId,
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<GradeEntry> result =
                Entry?.GradeSheetId == gradeSheetId
                    ? new[] { Entry }
                    : Array.Empty<GradeEntry>();

            return Task.FromResult(result);
        }

        public Task<GradeEntry?> GetEntryByIdAsync(
            long gradeEntryId,
            CancellationToken cancellationToken = default)
        {
            EntryReadInsideLock =
                Transaction?.IsInsideTransaction == true;

            return Task.FromResult(
                Entry?.GradeEntryId == gradeEntryId
                    ? Entry
                    : null);
        }

        public void UpdateEntry(
            GradeEntry gradeEntry)
        {
            EntryUpdatedInsideLock =
                Transaction?.IsInsideTransaction == true;

            UpdateCount++;
            Entry = gradeEntry;
        }

        public Task<IReadOnlyList<GradeChangeHistory>>
            GetChangeHistoryByEntryIdAsync(
                long gradeEntryId,
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<GradeChangeHistory> result =
                Histories
                    .Where(x => x.GradeEntryId == gradeEntryId)
                    .ToList();

            return Task.FromResult(result);
        }

        public Task AddChangeHistoryAsync(
            GradeChangeHistory history,
            CancellationToken cancellationToken = default)
        {
            HistoryAddedInsideLock =
                Transaction?.IsInsideTransaction == true;

            Histories.Add(history);

            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<ApprovalRecord>>
            GetApprovalRecordsBySheetIdAsync(
                int gradeSheetId,
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<ApprovalRecord> result =
                Array.Empty<ApprovalRecord>();

            return Task.FromResult(result);
        }

        public Task AddApprovalRecordAsync(
            ApprovalRecord approvalRecord,
            CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        public Task<bool> IsGradeEntryConsistentAsync(
            long gradeEntryId,
            CancellationToken cancellationToken = default)
        {
            ConsistencyCheckedInsideLock =
                Transaction?.IsInsideTransaction == true;

            return Task.FromResult(IsConsistent);
        }

        public Task<bool> UserAccountExistsAsync(
            int userId,
            CancellationToken cancellationToken = default)
        {
            UserCheckedInsideLock =
                Transaction?.IsInsideTransaction == true;

            return Task.FromResult(
                userId > 0 && UserExists);
        }

        public void UpdateSheet(
            GradeSheet gradeSheet)
        {
            Sheet = gradeSheet;
        }
    }
}
