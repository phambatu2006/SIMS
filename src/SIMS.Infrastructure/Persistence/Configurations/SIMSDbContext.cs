
using Microsoft.EntityFrameworkCore;
using SIMS.Domain.IdentityAcademic;
using SIMS.Domain.CourseEnrollment;
using SIMS.Domain.Grading;
using SIMS.Domain.Security;
using SIMS.Domain.Notifications;

namespace SIMS.Infrastructure.Persistence;

public class SIMSDbContext : DbContext
{
    // ==========================================
    // Constructor
    // ==========================================

    public SIMSDbContext(
        DbContextOptions<SIMSDbContext> options)
        : base(options)
    {
    }

    // ==========================================
    // A. Academic Structure & People
    // ==========================================

    public DbSet<Faculty> Faculties
        => Set<Faculty>();

    public DbSet<Major> Majors
        => Set<Major>();

    public DbSet<AdministrativeClass> AdministrativeClasses
        => Set<AdministrativeClass>();

    public DbSet<Student> Students
        => Set<Student>();

    public DbSet<Lecturer> Lecturers
        => Set<Lecturer>();

    public DbSet<UserAccount> UserAccounts
        => Set<UserAccount>();

    // ==========================================
    // B. Courses & Registration
    // ==========================================

    public DbSet<Course> Courses
        => Set<Course>();

    public DbSet<Semester> Semesters
        => Set<Semester>();

    public DbSet<RegistrationPeriod> RegistrationPeriods
        => Set<RegistrationPeriod>();

    public DbSet<CourseSection> CourseSections
        => Set<CourseSection>();

    public DbSet<ClassSchedule> ClassSchedules
        => Set<ClassSchedule>();

    public DbSet<Enrollment> Enrollments
        => Set<Enrollment>();

    // ==========================================
    // C. Grading & Grade Workflow
    // ==========================================

    public DbSet<GradeComponent> GradeComponents
        => Set<GradeComponent>();

    public DbSet<GradeSheet> GradeSheets
        => Set<GradeSheet>();

    public DbSet<GradeEntry> GradeEntries
        => Set<GradeEntry>();

    public DbSet<ApprovalRecord> ApprovalRecords
        => Set<ApprovalRecord>();

    public DbSet<GradeChangeHistory> GradeChangeHistories
        => Set<GradeChangeHistory>();

    // ==========================================
    // D. Security & Access Control
    // ==========================================

    public DbSet<Role> Roles
        => Set<Role>();

    public DbSet<Permission> Permissions
        => Set<Permission>();

    public DbSet<RolePermission> RolePermissions
        => Set<RolePermission>();

    public DbSet<UserRoleAssignment> UserRoleAssignments
        => Set<UserRoleAssignment>();

    public DbSet<UserScopeAssignment> UserScopeAssignments
        => Set<UserScopeAssignment>();

    public DbSet<AuditLog> AuditLogs
        => Set<AuditLog>();

    // ==========================================
    // E. Notifications
    // ==========================================

    public DbSet<Notification> Notifications
        => Set<Notification>();

    // ==========================================
    // EF Core Model Configuration
    // ==========================================

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Automatically apply all Fluent API
        // configurations in SIMS.Infrastructure.
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(SIMSDbContext).Assembly);
    }
}
