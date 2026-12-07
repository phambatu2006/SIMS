
using System.ComponentModel.DataAnnotations;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.UnitOfWork;

public sealed class UnitOfWork : IUnitOfWork
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly SIMSDbContext _context;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public UnitOfWork(SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 3. Save Changes
    // ==========================================

    public async Task<int> SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.SaveChangesAsync(
                cancellationToken);
        }
        catch (DbUpdateException ex)
            when (IsDuplicateActiveRoleError(ex))
        {
            // Preserve existing role validation.
            throw new ValidationException(
                "This role is already assigned to the account.",
                ex);
        }
        catch (DbUpdateException ex)
            when (IsDuplicateUsernameError(ex))
        {
            // Preserve existing username validation.
            throw new ValidationException(
                "Username already exists.",
                ex);
        }
        catch (DbUpdateException ex)
            when (IsDuplicateStudentLinkError(ex))
        {
            // A concurrent request may have linked
            // the selected Student profile first.
            throw new ValidationException(
                "This student profile is already linked " +
                "to another account. Please reload " +
                "the page and select an available student.",
                ex);
        }
        catch (DbUpdateException ex)
            when (IsDuplicateLecturerLinkError(ex))
        {
            // A concurrent request may have linked
            // the selected Lecturer profile first.
            throw new ValidationException(
                "This lecturer profile is already linked " +
                "to another account. Please reload " +
                "the page and select an available lecturer.",
                ex);
        }
    }

    // ==========================================
    // 4. SQL Server Duplicate Key Detection
    // ==========================================

    private static bool IsDuplicateKeyError(
        DbUpdateException exception,
        out SqlException? sqlException)
    {
        sqlException =
            exception.InnerException as SqlException;

        if (sqlException == null)
        {
            return false;
        }

        // 2601 = Duplicate unique index
        // 2627 = Duplicate unique constraint

        return sqlException.Number == 2601 ||
               sqlException.Number == 2627;
    }

    // ==========================================
    // 5. Duplicate Active Role Assignment
    // ==========================================

    private static bool IsDuplicateActiveRoleError(
        DbUpdateException exception)
    {
        if (!IsDuplicateKeyError(
                exception,
                out var sqlException))
        {
            return false;
        }

        return sqlException!.Message.Contains(
            "UX_UserRole_Active",
            StringComparison.OrdinalIgnoreCase);
    }

    // ==========================================
    // 6. Duplicate Username
    // ==========================================

    private static bool IsDuplicateUsernameError(
        DbUpdateException exception)
    {
        if (!IsDuplicateKeyError(
                exception,
                out var sqlException))
        {
            return false;
        }

        var message = sqlException!.Message;

        var isUserAccountTable =
            message.Contains(
                "UserAccount",
                StringComparison.OrdinalIgnoreCase);

        var isUsernameConstraint =
            message.Contains(
                "UQ__UserAcco__",
                StringComparison.OrdinalIgnoreCase) ||
            message.Contains(
                "UX_UserAccount_Username",
                StringComparison.OrdinalIgnoreCase) ||
            message.Contains(
                "UQ_UserAccount_Username",
                StringComparison.OrdinalIgnoreCase);

        return isUserAccountTable &&
               isUsernameConstraint;
    }

    // ==========================================
    // 7. Duplicate Student Profile Linking - NEW
    // ==========================================

    private static bool IsDuplicateStudentLinkError(
        DbUpdateException exception)
    {
        if (!IsDuplicateKeyError(
                exception,
                out var sqlException))
        {
            return false;
        }

        return sqlException!.Message.Contains(
            "UX_UserAccount_Student",
            StringComparison.OrdinalIgnoreCase);
    }

    // ==========================================
    // 8. Duplicate Lecturer Profile Linking - NEW
    // ==========================================

    private static bool IsDuplicateLecturerLinkError(
        DbUpdateException exception)
    {
        if (!IsDuplicateKeyError(
                exception,
                out var sqlException))
        {
            return false;
        }

        return sqlException!.Message.Contains(
            "UX_UserAccount_Lecturer",
            StringComparison.OrdinalIgnoreCase);
    }
}
