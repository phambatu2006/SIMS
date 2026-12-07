
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.CourseEnrollment;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class SemesterConfiguration
    : IEntityTypeConfiguration<Semester>
{
    public void Configure(EntityTypeBuilder<Semester> builder)
    {
        builder.ToTable("Semester", "dbo");

        builder.HasKey(s => s.SemesterId);

        builder.Property(s => s.SemesterId)
            .ValueGeneratedOnAdd();

        builder.Property(s => s.SemesterName)
            .IsRequired()
            .HasMaxLength(90)
            .IsUnicode(true);

        builder.HasIndex(s => s.SemesterName)
            .IsUnique();

        builder.Property(s => s.StartDate)
            .HasColumnType("date")
            .IsRequired();

        builder.Property(s => s.EndDate)
            .HasColumnType("date")
            .IsRequired();
    }
}
