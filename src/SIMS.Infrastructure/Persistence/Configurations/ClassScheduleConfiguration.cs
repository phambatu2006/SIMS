
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.CourseEnrollment;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class ClassScheduleConfiguration
    : IEntityTypeConfiguration<ClassSchedule>
{
    public void Configure(EntityTypeBuilder<ClassSchedule> builder)
    {
        builder.ToTable("ClassSchedule", "dbo");

        builder.HasKey(s => s.ScheduleId);

        builder.Property(s => s.ScheduleId)
            .ValueGeneratedOnAdd();

        builder.Property(s => s.DayOfWeek)
            .HasColumnType("tinyint")
            .IsRequired();

        builder.Property(s => s.StartTime)
            .HasColumnType("time")
            .IsRequired();

        builder.Property(s => s.EndTime)
            .HasColumnType("time")
            .IsRequired();

        builder.Property(s => s.Room)
            .IsRequired()
            .HasMaxLength(50)
            .IsUnicode(true);

        // Một lớp học phần có thể có nhiều lịch học.
        builder.HasOne<CourseSection>()
            .WithMany()
            .HasForeignKey(s => s.SectionId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
