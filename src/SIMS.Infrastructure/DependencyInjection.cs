
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Security;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Reporting;
using SIMS.Application.Services;

using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Repositories;
using SIMS.Infrastructure.Security;
using SIMS.Infrastructure.Transactions;

using UnitOfWorkImplementation =
    SIMS.Infrastructure.UnitOfWork.UnitOfWork;

namespace SIMS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddScoped<IAcademicReportQuery, AcademicReportQuery>();

        // ==========================================
        // 1. Database Connection
        // ==========================================

        var connectionString =
            configuration.GetConnectionString(
                "SIMSConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Connection string 'SIMSConnection' was not found.");
        }

        // ==========================================
        // 2. Entity Framework Core - SQL Server
        // ==========================================

        services.AddDbContext<SIMSDbContext>(options =>
        {
            options.UseSqlServer(connectionString);
        });

        // ==========================================
        // 3. Repository Registration
        // ==========================================

        // Student Repository
        services.AddScoped<
            IStudentRepository,
            StudentRepository>();

        // Lecturer Repository
        services.AddScoped<
            ILecturerRepository,
            LecturerRepository>();

        // Faculty Repository - NEW
        services.AddScoped<
            IFacultyRepository,
            FacultyRepository>();

        // Administrative Class Repository
        services.AddScoped<
            IAdministrativeClassRepository,
            AdministrativeClassRepository>();

        // User Account Repository
        services.AddScoped<
            IUserAccountRepository,
            UserAccountRepository>();

        // Login Attempt Repository
        // Automatic Account Lockout
        services.AddScoped<
            ILoginAttemptRepository,
            LoginAttemptRepository>();

        // User Permission Repository
        services.AddScoped<
            IUserPermissionRepository,
            UserPermissionRepository>();

        // Role Assignment Repository
        services.AddScoped<
            IUserRoleAssignmentRepository,
            UserRoleAssignmentRepository>();

        // ==========================================
        // 4. Role Revocation Repository
        // ==========================================

        services.AddScoped<
            IRoleRevocationRepository,
            RoleRevocationRepository>();

        // ==========================================
        // 5. Unit of Work
        // ==========================================

        services.AddScoped<
            IUnitOfWork,
            UnitOfWorkImplementation>();

        // ==========================================
        // 6. Application Services
        // ==========================================

        // Student Service
        services.AddScoped<
            IStudentService,
            StudentService>();

        // Lecturer Service
        services.AddScoped<
            ILecturerService,
            LecturerService>();

        // Faculty Lookup Service - NEW
        services.AddScoped<
            IFacultyLookupService,
            FacultyLookupService>();

        // Administrative Class Service
        services.AddScoped<
            IAdministrativeClassService,
            AdministrativeClassService>();

        // Authentication Service
        services.AddScoped<
            IAuthenticationService,
            AuthenticationService>();

        // ==========================================
        // 7. Role Revocation Transaction
        // ==========================================

        services.AddScoped<
            IRoleRevocationTransaction,
            SqlServerRoleRevocationTransaction>();

        // ==========================================
        // 8. Password Security
        // ==========================================

        services.AddScoped<
            IPasswordHasher,
            PasswordHasherService>();

        // ==========================================
        // 9. Health Checks
        // ==========================================

        services.AddHealthChecks();

        return services;
    }
}
