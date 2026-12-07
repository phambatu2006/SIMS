
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces.Repositories;
using SIMS.Domain.Grading;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class GradeApprovalRecordRepository
    : IGradeApprovalRecordRepository
{
    private readonly SIMSDbContext _context;

    public GradeApprovalRecordRepository(
        SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 1. ADD APPROVAL RECORD
    // ==========================================

    public async Task AddAsync(
        ApprovalRecord approvalRecord,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(
            approvalRecord);

        await _context.ApprovalRecords.AddAsync(
            approvalRecord,
            cancellationToken);

        // Do not call SaveChangesAsync here.
        //
        // GradeService will save GradeSheet
        // and ApprovalRecord together through
        // IUnitOfWork inside a transaction.
    }

    // ==========================================
    // 2. GET APPROVAL HISTORY
    // ==========================================

    public async Task<IReadOnlyList<ApprovalRecord>>
        GetByGradeSheetIdAsync(
            int gradeSheetId,
            CancellationToken cancellationToken = default)
    {
        if (gradeSheetId <= 0)
        {
            return Array.Empty<ApprovalRecord>();
        }

        return await _context.ApprovalRecords
            .AsNoTracking()
            .Where(x =>
                x.GradeSheetId == gradeSheetId)
            .OrderByDescending(x => x.DecidedAt)
            .ThenByDescending(x => x.ApprovalRecordId)
            .ToListAsync(cancellationToken);
    }
}
