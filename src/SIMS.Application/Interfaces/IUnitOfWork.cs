
namespace SIMS.Application.Interfaces;

public interface IUnitOfWork
{
    // ==========================================
    // Save Changes
    // ==========================================

    // Save all pending changes to the database.
    // Returns the number of affected state entries.
    Task<int> SaveChangesAsync(
        CancellationToken cancellationToken = default);
}
