
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace SIMS.Application.Interfaces.Repositories;

public interface IGradeUserRoleRepository
{
    // ==========================================
    // 1. GET ACTIVE ROLE NAMES
    // ==========================================

    // Returns active role names assigned
    // to the specified SIMS user.
    //
    // UserId must originate from a trusted
    // authentication context.
    //
    // This repository does not grant
    // permissions or authorize actions.

    Task<IReadOnlyList<string>> GetActiveRoleNamesAsync(
        int userId,
        CancellationToken cancellationToken = default);
}
