
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.IdentityAcademic;
using SIMS.Domain.Security;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class UserRoleAssignmentConfiguration
    : IEntityTypeConfiguration<UserRoleAssignment>
{
    public void Configure(
        EntityTypeBuilder<UserRoleAssignment> builder)
    {
        // ==========================================
        // 1. Table Mapping
        // ==========================================

        builder.ToTable("UserRoleAssignment", "dbo");

        // ==========================================
        // 2. Primary Key
        // ==========================================

        builder.HasKey(a => a.AssignmentId);

        builder.Property(a => a.AssignmentId)
            .ValueGeneratedOnAdd();

        // ==========================================
        // 3. Column Configuration
        // ==========================================

        builder.Property(a => a.AssignedAt)
            .HasColumnType("datetime2")
            .IsRequired();

        builder.Property(a => a.Status)
            .IsRequired()
            .HasMaxLength(20)
            .IsUnicode(false);

        // ==========================================
        // 4. Foreign Keys
        // ==========================================

        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<Role>()
            .WithMany()
            .HasForeignKey(a => a.RoleId)
            .OnDelete(DeleteBehavior.NoAction);

        // ==========================================
        // 5. Filtered Unique Index
        // ==========================================

        builder.HasIndex(a => new
        {
            a.UserId,
            a.RoleId
        })
            .IsUnique()
            .HasDatabaseName("UX_UserRole_Active")
            .HasFilter("([Status]='Active')");
    }
}
