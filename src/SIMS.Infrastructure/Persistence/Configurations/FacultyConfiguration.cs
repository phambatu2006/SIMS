
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class FacultyConfiguration
    : IEntityTypeConfiguration<Faculty>
{
    public void Configure(
        EntityTypeBuilder<Faculty> builder)
    {
        // ==========================================
        // 1. Table Mapping
        // ==========================================

        builder.ToTable("Faculty", "dbo");

        // ==========================================
        // 2. Primary Key
        // ==========================================

        builder.HasKey(f => f.FacultyId);

        builder.Property(f => f.FacultyId)
            .ValueGeneratedOnAdd();

        // ==========================================
        // 3. Column Configuration
        // ==========================================

        // FacultyName: nvarchar(150) NOT NULL
        builder.Property(f => f.FacultyName)
            .IsRequired()
            .HasMaxLength(150)
            .IsUnicode(true);

        // ==========================================
        // 4. Unique Index
        // ==========================================

        // Prevent duplicate faculty names.
        builder.HasIndex(f => f.FacultyName)
            .IsUnique();
    }
}
