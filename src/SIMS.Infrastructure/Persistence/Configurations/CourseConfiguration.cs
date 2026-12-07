
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.CourseEnrollment;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class CourseConfiguration
    : IEntityTypeConfiguration<Course>
{
    public void Configure(
        EntityTypeBuilder<Course> builder)
    {
        // ==========================================
        // 1. Table Mapping
        // ==========================================

        builder.ToTable("Course", "dbo");

        // ==========================================
        // 2. Primary Key
        // ==========================================

        builder.HasKey(c => c.CourseId);

        builder.Property(c => c.CourseId)
            .ValueGeneratedOnAdd();

        // ==========================================
        // 3. Column Configuration
        // ==========================================

        // CourseCode: varchar(32) NOT NULL
        builder.Property(c => c.CourseCode)
            .IsRequired()
            .HasMaxLength(32)
            .IsUnicode(false);

        // CourseName: nvarchar(160) NOT NULL
        builder.Property(c => c.CourseName)
            .IsRequired()
            .HasMaxLength(160)
            .IsUnicode(true);

        // Credits: int NOT NULL
        builder.Property(c => c.Credits)
            .IsRequired();

        // ==========================================
        // 4. Unique Index
        // ==========================================

        // Each course must have a unique code.
        builder.HasIndex(c => c.CourseCode)
            .IsUnique();
    }
}
