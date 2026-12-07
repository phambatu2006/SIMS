
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.CourseEnrollment;
using SIMS.Domain.Grading;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class GradeSheetConfiguration
    : IEntityTypeConfiguration<GradeSheet>
{
    public void Configure(
        EntityTypeBuilder<GradeSheet> builder)
    {
        builder.ToTable("GradeSheet", "dbo");

        builder.HasKey(g => g.GradeSheetId);

        builder.Property(g => g.GradeSheetId)
            .ValueGeneratedOnAdd();

        builder.Property(g => g.Status)
            .IsRequired()
            .HasMaxLength(24)
            .IsUnicode(false);

        builder.Property(g => g.SubmittedAt)
            .HasColumnType("datetime2");

        builder.Property(g => g.ApprovedAt)
            .HasColumnType("datetime2");

        builder.Property(g => g.PublishedAt)
            .HasColumnType("datetime2");

        // SQL Server RowVersion: kiểm soát cập nhật đồng thời.
        builder.Property(g => g.RowVersion)
            .IsRowVersion()
            .IsRequired();

        // Mỗi bảng điểm thuộc một lớp học phần.
        builder.HasOne<CourseSection>()
            .WithOne()
            .HasForeignKey<GradeSheet>(g => g.SectionId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
