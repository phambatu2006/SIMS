
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class MajorConfiguration
    : IEntityTypeConfiguration<Major>
{
    public void Configure(
        EntityTypeBuilder<Major> builder)
    {
        // ==========================================
        // 1. Table Mapping
        // ==========================================

        builder.ToTable("Major", "dbo");

        // ==========================================
        // 2. Primary Key
        // ==========================================

        builder.HasKey(m => m.MajorId);

        builder.Property(m => m.MajorId)
            .ValueGeneratedOnAdd();

        // ==========================================
        // 3. Column Configuration
        // ==========================================

        // MajorName: nvarchar(150) NOT NULL
        builder.Property(m => m.MajorName)
            .IsRequired()
            .HasMaxLength(150)
            .IsUnicode(true);

        // ==========================================
        // 4. Foreign Key
        // ==========================================

        // Major -> Faculty
        builder.HasOne<Faculty>()
            .WithMany()
            .HasForeignKey(m => m.FacultyId)
            .OnDelete(DeleteBehavior.NoAction);

        // ==========================================
        // 5. Unique Index
        // ==========================================

        // Prevent duplicate major names
        // within the same faculty.
        builder.HasIndex(m => new
        {
            m.FacultyId,
            m.MajorName
        })
            .IsUnique()
            .HasDatabaseName("UQ_Major_NameFaculty");
    }
}
