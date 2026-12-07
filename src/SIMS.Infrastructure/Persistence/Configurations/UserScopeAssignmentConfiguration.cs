
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.IdentityAcademic;
using SIMS.Domain.Security;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class UserScopeAssignmentConfiguration
    : IEntityTypeConfiguration<UserScopeAssignment>
{
    public void Configure(
        EntityTypeBuilder<UserScopeAssignment> builder)
    {
        builder.ToTable("UserScopeAssignment", "dbo");

        builder.HasKey(s => s.ScopeAssignmentId);

        builder.Property(s => s.ScopeAssignmentId)
            .ValueGeneratedOnAdd();

        builder.Property(s => s.ScopeType)
            .IsRequired()
            .HasMaxLength(30)
            .IsUnicode(false);

        builder.Property(s => s.ScopeReferenceId)
            .IsRequired()
            .HasMaxLength(60)
            .IsUnicode(false);

        builder.Property(s => s.ValidFrom)
            .HasColumnType("datetime2")
            .IsRequired();

        builder.Property(s => s.ValidTo)
            .HasColumnType("datetime2");

        // UserScopeAssignment -> UserAccount
        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
