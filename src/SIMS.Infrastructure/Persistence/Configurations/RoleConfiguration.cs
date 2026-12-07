
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.Security;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class RoleConfiguration
    : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        // ==========================================
        // 1. Table Mapping
        // ==========================================

        builder.ToTable("Role", "dbo");

        // ==========================================
        // 2. Primary Key
        // ==========================================

        builder.HasKey(r => r.RoleId);

        builder.Property(r => r.RoleId)
            .ValueGeneratedOnAdd();

        // ==========================================
        // 3. Column Configuration
        // ==========================================

        // RoleName: varchar(60) NOT NULL
        builder.Property(r => r.RoleName)
            .IsRequired()
            .HasMaxLength(60)
            .IsUnicode(false);

        // Description: nvarchar(250) NULL
        builder.Property(r => r.Description)
            .HasMaxLength(250)
            .IsUnicode(true);

        // ==========================================
        // 4. Unique Index
        // ==========================================

        // RoleName must be unique.
        builder.HasIndex(r => r.RoleName)
            .IsUnique();
    }
}
