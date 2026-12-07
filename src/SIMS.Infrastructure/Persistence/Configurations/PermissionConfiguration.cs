
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.Security;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class PermissionConfiguration
    : IEntityTypeConfiguration<Permission>
{
    public void Configure(
        EntityTypeBuilder<Permission> builder)
    {
        // ==========================================
        // 1. Table Mapping
        // ==========================================

        builder.ToTable("Permission", "dbo");

        // ==========================================
        // 2. Primary Key
        // ==========================================

        builder.HasKey(p => p.PermissionId);

        builder.Property(p => p.PermissionId)
            .ValueGeneratedOnAdd();

        // ==========================================
        // 3. Column Configuration
        // ==========================================

        // PermissionCode: varchar(100) NOT NULL
        builder.Property(p => p.PermissionCode)
            .IsRequired()
            .HasMaxLength(100)
            .IsUnicode(false);

        // PermissionName: nvarchar(150) NOT NULL
        builder.Property(p => p.PermissionName)
            .IsRequired()
            .HasMaxLength(150)
            .IsUnicode(true);

        // ==========================================
        // 4. Unique Index
        // ==========================================

        // Each permission must have a unique code.
        builder.HasIndex(p => p.PermissionCode)
            .IsUnique();
    }
}
