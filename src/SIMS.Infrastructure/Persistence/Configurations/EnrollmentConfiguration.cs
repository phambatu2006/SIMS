
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.CourseEnrollment;
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class EnrollmentConfiguration
    : IEntityTypeConfiguration<Enrollment>
{
    public void Configure(
        EntityTypeBuilder<Enrollment> builder)
    {
        // ==========================================
        // 1. Table Mapping
        // ==========================================

        builder.ToTable("Enrollment", "dbo");

        // ==========================================
        // 2. Primary Key
        // ==========================================

        builder.HasKey(e => e.EnrollmentId);

        builder.Property(e => e.EnrollmentId)
            .ValueGeneratedOnAdd();

        // ==========================================
        // 3. Column Configuration
        // ==========================================

        // RegisteredAt: datetime2 NOT NULL
        builder.Property(e => e.RegisteredAt)
            .HasColumnType("datetime2")
            .IsRequired();

        // RegistrationStatus: varchar(24) NOT NULL
        builder.Property(e => e.RegistrationStatus)
            .IsRequired()
            .HasMaxLength(24)
            .IsUnicode(false);

        // ==========================================
        // 4. Foreign Keys
        // ==========================================

        // Enrollment -> Student
        builder.HasOne<Student>()
            .WithMany()
            .HasForeignKey(e => e.StudentId)
            .OnDelete(DeleteBehavior.NoAction);

        // Enrollment -> CourseSection
        builder.HasOne<CourseSection>()
            .WithMany()
            .HasForeignKey(e => e.SectionId)
            .OnDelete(DeleteBehavior.NoAction);

        // ==========================================
        // 5. Filtered Unique Index
        // ==========================================

        // Prevent duplicate enrollment in the
        // same section when status is Registered
        // or Completed.

        builder.HasIndex(e => new
        {
            e.StudentId,
            e.SectionId
        })
            .IsUnique()
            .HasDatabaseName(
                "UX_Enrollment_StudentSection_Active")
            .HasFilter(
                "([RegistrationStatus] IN ('Registered', 'Completed'))");
    }
}
