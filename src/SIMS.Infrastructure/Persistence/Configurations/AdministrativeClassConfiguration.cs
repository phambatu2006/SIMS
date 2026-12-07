
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class AdministrativeClassConfiguration
    : IEntityTypeConfiguration<AdministrativeClass>
{
    public void Configure(
        EntityTypeBuilder<AdministrativeClass> builder)
    {
        // ==========================================
        // 1. Table Mapping
        // ==========================================

        builder.ToTable("AdministrativeClass", "dbo");

        // ==========================================
        // 2. Primary Key
        // ==========================================

        builder.HasKey(c => c.ClassId);

        builder.Property(c => c.ClassId)
            .ValueGeneratedOnAdd();

        // ==========================================
        // 3. Column Configuration
        // ==========================================

        // ClassName: nvarchar(40) NOT NULL
        builder.Property(c => c.ClassName)
            .IsRequired()
            .HasMaxLength(40)
            .IsUnicode(true);

        // ==========================================
        // 4. Foreign Key
        // ==========================================

        // AdministrativeClass -> Major
        builder.HasOne<Major>()
            .WithMany()
            .HasForeignKey(c => c.MajorId)
            .OnDelete(DeleteBehavior.NoAction);

        // ==========================================
        // 5. Unique Index
        // ==========================================

        // Each administrative class must
        // have a unique class name.
        builder.HasIndex(c => c.ClassName)
            .IsUnique();
    }
}
