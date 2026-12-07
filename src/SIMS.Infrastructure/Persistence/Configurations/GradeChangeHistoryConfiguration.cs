
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.Grading;
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class GradeChangeHistoryConfiguration
    : IEntityTypeConfiguration<GradeChangeHistory>
{
    public void Configure(
        EntityTypeBuilder<GradeChangeHistory> builder)
    {
        builder.ToTable("GradeChangeHistory", "dbo");

        builder.HasKey(h => h.HistoryId);

        builder.Property(h => h.HistoryId)
            .ValueGeneratedOnAdd();

        builder.Property(h => h.OldScore)
            .HasPrecision(4, 2);

        builder.Property(h => h.NewScore)
            .HasPrecision(4, 2)
            .IsRequired();

        builder.Property(h => h.Reason)
            .IsRequired()
            .HasMaxLength(600)
            .IsUnicode(true);

        builder.Property(h => h.ChangedAt)
            .HasColumnType("datetime2")
            .IsRequired();

        // Một bản ghi điểm có thể có nhiều lần chỉnh sửa.
        builder.HasOne<GradeEntry>()
            .WithMany()
            .HasForeignKey(h => h.GradeEntryId)
            .OnDelete(DeleteBehavior.NoAction);

        // Một tài khoản có thể chỉnh sửa nhiều bản ghi điểm.
        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(h => h.ChangedBy)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
