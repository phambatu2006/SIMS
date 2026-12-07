
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.IdentityAcademic;
using SIMS.Domain.Security;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class AuditLogConfiguration
    : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(
        EntityTypeBuilder<AuditLog> builder)
    {
        // ==========================================
        // 1. Table Mapping
        // ==========================================

        builder.ToTable("AuditLog", "dbo");

        // ==========================================
        // 2. Primary Key
        // ==========================================

        builder.HasKey(a => a.AuditLogId);

        builder.Property(a => a.AuditLogId)
            .ValueGeneratedOnAdd();

        // ==========================================
        // 3. Column Configuration
        // ==========================================

        // Action: nvarchar(100) NOT NULL
        builder.Property(a => a.Action)
            .IsRequired()
            .HasMaxLength(100)
            .IsUnicode(true);

        // EntityType: nvarchar(80) NOT NULL
        builder.Property(a => a.EntityType)
            .IsRequired()
            .HasMaxLength(80)
            .IsUnicode(true);

        // EntityId: nvarchar(80) NOT NULL
        builder.Property(a => a.EntityId)
            .IsRequired()
            .HasMaxLength(80)
            .IsUnicode(true);

        // Details: nvarchar(max) NULL
        builder.Property(a => a.Details)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        // CreatedAt: datetime2 NOT NULL
        builder.Property(a => a.CreatedAt)
            .HasColumnType("datetime2")
            .IsRequired();

        // ==========================================
        // 4. Foreign Key
        // ==========================================

        // AuditLog -> UserAccount
        // UserId is nullable.
        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(a => a.UserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
