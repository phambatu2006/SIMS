
using Microsoft.Extensions.DependencyInjection;

using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;

namespace SIMS.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(
        this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // ==========================================
        // 1. Account Management
        // ==========================================

        services.AddScoped<
            IUserAccountService,
            UserAccountService>();

        // ==========================================
        // 2. Role Assignment
        // ==========================================

        services.AddScoped<
            IUserRoleAssignmentService,
            UserRoleAssignmentService>();

        // ==========================================
        // 3. Role Revocation - NEW
        // ==========================================

        services.AddScoped<
            IRoleRevocationService,
            RoleRevocationService>();

        return services;
    }
}
