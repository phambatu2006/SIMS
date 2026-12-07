
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.CourseEnrollment;
using SIMS.Domain.Grading;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class GradeComponentConfiguration
    : IEntityTypeConfiguration<GradeComponent>
{
    public void Configure(
        EntityTypeBuilder<GradeComponent> builder)
    {
        // ==========================================
        // 1. Table Mapping
        // ==========================================

        builder.ToTable("GradeComponent", "dbo");

        // ==========================================
        // 2. Primary Key
        // ==========================================

        builder.HasKey(g => g.ComponentId);

        builder.Property(g => g.ComponentId)
            .ValueGeneratedOnAdd();

        // ==========================================
        // 3. Column Configuration
        // ==========================================

        builder.Property(g => g.ComponentName)
            .IsRequired()
            .HasMaxLength(90)
            .IsUnicode(true);

        builder.Property(g => g.Weight)
            .HasPrecision(5, 2)
            .IsRequired();

        builder.Property(g => g.IsRequired)
            .IsRequired();

        // ==========================================
        // 4. Foreign Key
        // ==========================================

        // GradeComponent -> Course
        builder.HasOne<Course>()
            .WithMany()
            .HasForeignKey(g => g.CourseId)
            .OnDelete(DeleteBehavior.NoAction);

        // ==========================================
        // 5. Unique Constraint
        // ==========================================

        // Each course cannot contain two
        // grade components with the same name.
        builder.HasIndex(g => new
        {
            g.CourseId,
            g.ComponentName
        })
            .IsUnique()
            .HasDatabaseName("UQ_Component_CourseName");
    }
}
