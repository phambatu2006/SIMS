
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class LecturerConfiguration
    : IEntityTypeConfiguration<Lecturer>
{
    public void Configure(
        EntityTypeBuilder<Lecturer> builder)
    {
        // ==========================================
        // 1. Table Mapping
        // ==========================================

        builder.ToTable("Lecturer", "dbo");

        // ==========================================
        // 2. Primary Key
        // ==========================================

        builder.HasKey(l => l.LecturerId);

        builder.Property(l => l.LecturerId)
            .ValueGeneratedOnAdd();

        // ==========================================
        // 3. Column Configuration
        // ==========================================

        // LecturerCode: varchar(32) NOT NULL
        builder.Property(l => l.LecturerCode)
            .IsRequired()
            .HasMaxLength(32)
            .IsUnicode(false);

        // FullName: nvarchar(150) NOT NULL
        builder.Property(l => l.FullName)
            .IsRequired()
            .HasMaxLength(150)
            .IsUnicode(true);

        // Email: varchar(255) NOT NULL
        builder.Property(l => l.Email)
            .IsRequired()
            .HasMaxLength(255)
            .IsUnicode(false);

        // Status: varchar(24) NOT NULL
        builder.Property(l => l.Status)
            .IsRequired()
            .HasMaxLength(24)
            .IsUnicode(false);

        // ==========================================
        // 4. Foreign Key
        // ==========================================

        // Lecturer -> Faculty
        builder.HasOne<Faculty>()
            .WithMany()
            .HasForeignKey(l => l.FacultyId)
            .OnDelete(DeleteBehavior.NoAction);

        // ==========================================
        // 5. Unique Indexes
        // ==========================================

        // Each lecturer must have a unique code.
        builder.HasIndex(l => l.LecturerCode)
            .IsUnique();

        // Each lecturer must have a unique email.
        builder.HasIndex(l => l.Email)
            .IsUnique();
    }
}
