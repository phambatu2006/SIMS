
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.CourseEnrollment;
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class CourseSectionConfiguration
    : IEntityTypeConfiguration<CourseSection>
{
    public void Configure(
        EntityTypeBuilder<CourseSection> builder)
    {
        // ==========================================
        // 1. Table Mapping
        // ==========================================

        builder.ToTable("CourseSection", "dbo");

        // ==========================================
        // 2. Primary Key
        // ==========================================

        builder.HasKey(s => s.SectionId);

        builder.Property(s => s.SectionId)
            .ValueGeneratedOnAdd();

        // ==========================================
        // 3. Column Configuration
        // ==========================================

        // SectionCode: varchar(45) NOT NULL
        builder.Property(s => s.SectionCode)
            .IsRequired()
            .HasMaxLength(45)
            .IsUnicode(false);

        // Capacity: int NOT NULL
        builder.Property(s => s.Capacity)
            .IsRequired();

        // Status: varchar(24) NOT NULL
        builder.Property(s => s.Status)
            .IsRequired()
            .HasMaxLength(24)
            .IsUnicode(false);

        // ==========================================
        // 4. Foreign Keys
        // ==========================================

        // CourseSection -> Course
        builder.HasOne<Course>()
            .WithMany()
            .HasForeignKey(s => s.CourseId)
            .OnDelete(DeleteBehavior.NoAction);

        // CourseSection -> Semester
        builder.HasOne<Semester>()
            .WithMany()
            .HasForeignKey(s => s.SemesterId)
            .OnDelete(DeleteBehavior.NoAction);

        // CourseSection -> Lecturer
        builder.HasOne<Lecturer>()
            .WithMany()
            .HasForeignKey(s => s.LecturerId)
            .OnDelete(DeleteBehavior.NoAction);

        // ==========================================
        // 5. Unique Index - SectionCode
        // ==========================================

        // Each course section must have
        // a unique SectionCode.
        builder.HasIndex(s => s.SectionCode)
            .IsUnique();
    }
}
