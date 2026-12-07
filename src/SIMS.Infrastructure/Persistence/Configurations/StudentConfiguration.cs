
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class StudentConfiguration
    : IEntityTypeConfiguration<Student>
{
    public void Configure(
        EntityTypeBuilder<Student> builder)
    {
        // ==========================================
        // 1. Table Mapping
        // ==========================================

        builder.ToTable("Student", "dbo");

        // ==========================================
        // 2. Primary Key
        // ==========================================

        builder.HasKey(s => s.StudentId);

        builder.Property(s => s.StudentId)
            .ValueGeneratedOnAdd();

        // ==========================================
        // 3. Column Configuration
        // ==========================================

        // StudentCode: varchar(32) NOT NULL
        builder.Property(s => s.StudentCode)
            .IsRequired()
            .HasMaxLength(32)
            .IsUnicode(false);

        // FullName: nvarchar(150) NOT NULL
        builder.Property(s => s.FullName)
            .IsRequired()
            .HasMaxLength(150)
            .IsUnicode(true);

        // Email: varchar(255) NOT NULL
        builder.Property(s => s.Email)
            .IsRequired()
            .HasMaxLength(255)
            .IsUnicode(false);

        // Phone: varchar(25) NULL
        builder.Property(s => s.Phone)
            .IsRequired(false)
            .HasMaxLength(25)
            .IsUnicode(false);

        // Status: varchar(24) NOT NULL
        builder.Property(s => s.Status)
            .IsRequired()
            .HasMaxLength(24)
            .IsUnicode(false);

        // ==========================================
        // 4. Foreign Key
        // ==========================================

        // Student -> AdministrativeClass
        builder.HasOne<AdministrativeClass>()
            .WithMany()
            .HasForeignKey(s => s.ClassId)
            .OnDelete(DeleteBehavior.NoAction);

        // ==========================================
        // 5. Unique Indexes
        // ==========================================

        // StudentCode must be unique.
        builder.HasIndex(s => s.StudentCode)
            .IsUnique();

        // Email must be unique.
        builder.HasIndex(s => s.Email)
            .IsUnique();
    }
}
