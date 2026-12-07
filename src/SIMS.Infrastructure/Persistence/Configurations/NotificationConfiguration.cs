
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.IdentityAcademic;
using SIMS.Domain.Notifications;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class NotificationConfiguration
    : IEntityTypeConfiguration<Notification>
{
    public void Configure(
        EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notification", "dbo");

        // Primary Key
        builder.HasKey(n => n.NotificationId);

        builder.Property(n => n.NotificationId)
            .ValueGeneratedOnAdd();

        // Title: nvarchar(180) NOT NULL
        builder.Property(n => n.Title)
            .IsRequired()
            .HasMaxLength(180)
            .IsUnicode(true);

        // Message: nvarchar(2000) NOT NULL
        builder.Property(n => n.Message)
            .IsRequired()
            .HasMaxLength(2000)
            .IsUnicode(true);

        // CreatedAt: datetime2 NOT NULL
        builder.Property(n => n.CreatedAt)
            .HasColumnType("datetime2")
            .IsRequired();

        // IsRead: bit NOT NULL
        builder.Property(n => n.IsRead)
            .IsRequired();

        // Notification -> UserAccount
        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(n => n.UserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
