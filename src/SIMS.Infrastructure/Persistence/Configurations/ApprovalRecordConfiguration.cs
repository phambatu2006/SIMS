
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.Grading;
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class ApprovalRecordConfiguration
    : IEntityTypeConfiguration<ApprovalRecord>
{
    public void Configure(
        EntityTypeBuilder<ApprovalRecord> builder)
    {
        builder.ToTable("ApprovalRecord", "dbo");

        builder.HasKey(a => a.ApprovalRecordId);

        builder.Property(a => a.ApprovalRecordId)
            .ValueGeneratedOnAdd();

        builder.Property(a => a.Decision)
            .IsRequired()
            .HasMaxLength(24)
            .IsUnicode(false);

        builder.Property(a => a.Reason)
            .HasMaxLength(600)
            .IsUnicode(true);

        builder.Property(a => a.DecidedAt)
            .HasColumnType("datetime2")
            .IsRequired();

        // Một bảng điểm có thể có nhiều lần phê duyệt.
        builder.HasOne<GradeSheet>()
            .WithMany()
            .HasForeignKey(a => a.GradeSheetId)
            .OnDelete(DeleteBehavior.NoAction);

        // Một tài khoản có thể thực hiện nhiều quyết định.
        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(a => a.DecidedBy)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
