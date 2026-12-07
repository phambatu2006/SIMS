
namespace SIMS.Application.Authorization;

public static class RegistrationPeriodPermissions
{
    // ==========================================
    // 1. View Registration Periods
    // ==========================================

    public const string View =
        "registrationperiods.read";

    // ==========================================
    // 2. Manage Registration Periods
    // ==========================================

    public const string Manage =
        "registrationperiods.manage";

    // ==========================================
    // 3. Create Registration Period
    // ==========================================

    public const string Create = Manage;

    // ==========================================
    // 4. Edit Registration Period
    // ==========================================

    public const string Update = Manage;

    // ==========================================
    // 5. Change Registration Period Status
    // ==========================================

    public const string ChangeStatus = Manage;
}
