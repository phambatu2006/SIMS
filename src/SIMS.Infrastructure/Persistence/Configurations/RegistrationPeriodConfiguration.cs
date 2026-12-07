
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.CourseEnrollment;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class RegistrationPeriodConfiguration
    : IEntityTypeConfiguration<RegistrationPeriod>
{
    public void Configure(
        EntityTypeBuilder<RegistrationPeriod> builder)
    {
        builder.ToTable("RegistrationPeriod", "dbo");

        builder.HasKey(r => r.RegistrationPeriodId);

        builder.Property(r => r.RegistrationPeriodId)
            .ValueGeneratedOnAdd();

        builder.Property(r => r.PeriodName)
            .IsRequired()
            .HasMaxLength(100)
            .IsUnicode(true);

        builder.Property(r => r.StartAt)
            .HasColumnType("datetime2")
            .IsRequired();

        builder.Property(r => r.EndAt)
            .HasColumnType("datetime2")
            .IsRequired();

        builder.Property(r => r.Status)
            .IsRequired()
            .HasMaxLength(24)
            .IsUnicode(false);

        // Một học kỳ có thể có nhiều đợt đăng ký.
        builder.HasOne<Semester>()
            .WithMany()
            .HasForeignKey(r => r.SemesterId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
