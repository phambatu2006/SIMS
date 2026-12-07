
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.CourseEnrollment;
using SIMS.Domain.Grading;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class GradeEntryConfiguration
    : IEntityTypeConfiguration<GradeEntry>
{
    public void Configure(
        EntityTypeBuilder<GradeEntry> builder)
    {
        // ==========================================
        // 1. Table Mapping
        // ==========================================

        builder.ToTable("GradeEntry", "dbo");

        // ==========================================
        // 2. Primary Key
        // ==========================================

        builder.HasKey(g => g.GradeEntryId);

        builder.Property(g => g.GradeEntryId)
            .ValueGeneratedOnAdd();

        // ==========================================
        // 3. Column Configuration
        // ==========================================

        builder.Property(g => g.Score)
            .HasPrecision(4, 2);

        builder.Property(g => g.UpdatedAt)
            .HasColumnType("datetime2");

        // ==========================================
        // 4. Foreign Keys
        // ==========================================

        // GradeEntry -> GradeSheet
        builder.HasOne<GradeSheet>()
            .WithMany()
            .HasForeignKey(g => g.GradeSheetId)
            .OnDelete(DeleteBehavior.NoAction);

        // GradeEntry -> Enrollment
        builder.HasOne<Enrollment>()
            .WithMany()
            .HasForeignKey(g => g.EnrollmentId)
            .OnDelete(DeleteBehavior.NoAction);

        // GradeEntry -> GradeComponent
        builder.HasOne<GradeComponent>()
            .WithMany()
            .HasForeignKey(g => g.ComponentId)
            .OnDelete(DeleteBehavior.NoAction);

        // ==========================================
        // 5. Unique Index
        // ==========================================

        builder.HasIndex(g => new
        {
            g.EnrollmentId,
            g.ComponentId
        })
            .IsUnique()
            .HasDatabaseName(
                "UQ_GradeEntry_EnrollmentComponent");
    }
}
