
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Infrastructure.Persistence.Configurations;

public sealed class UserAccountConfiguration
    : IEntityTypeConfiguration<UserAccount>
{
    public void Configure(
        EntityTypeBuilder<UserAccount> builder)
    {
        // ==========================================
        // 1. Table and Primary Key
        // ==========================================

        builder.ToTable("UserAccount", "dbo");

        builder.HasKey(u => u.UserId);

        builder.Property(u => u.UserId)
            .ValueGeneratedOnAdd();

        // ==========================================
        // 2. Username
        // ==========================================

        builder.Property(u => u.Username)
            .IsRequired()
            .HasMaxLength(100)
            .IsUnicode(true);

        builder.HasIndex(u => u.Username)
            .IsUnique();

        // ==========================================
        // 3. Password Hash
        // ==========================================

        builder.Property(u => u.PasswordHash)
            .IsRequired()
            .HasMaxLength(500)
            .IsUnicode(true);

        // ==========================================
        // 4. Security Stamp
        // ==========================================

        builder.Property(u => u.SecurityStamp)
            .IsRequired()
            .HasColumnType("varchar(36)")
            .HasMaxLength(36)
            .HasDefaultValueSql(
                "CONVERT(VARCHAR(36), NEWID())");

        // ==========================================
        // 5. Account Status
        // ==========================================

        builder.Property(u => u.IsLocked)
            .IsRequired();

        builder.Property(u => u.Status)
            .IsRequired()
            .HasMaxLength(24)
            .IsUnicode(false);

        // ==========================================
        // 5.1 Automatic Account Lockout
        // ==========================================

        // Count consecutive failed login attempts.
        builder.Property(u => u.FailedLoginAttempts)
            .IsRequired()
            .HasDefaultValue(0);

        // UTC time when automatic lockout expires.
        // NULL means no automatic lockout.
        builder.Property(u => u.LockoutEndUtc)
            .HasColumnType("datetime2")
            .IsRequired(false);

        // ==========================================
        // 6. Student Relationship
        // ==========================================

        // Một tài khoản có thể liên kết với
        // một hồ sơ sinh viên.
        builder.HasOne<Student>()
            .WithOne()
            .HasForeignKey<UserAccount>(u => u.StudentId)
            .OnDelete(DeleteBehavior.NoAction);

        // ==========================================
        // 7. Lecturer Relationship
        // ==========================================

        // Một tài khoản có thể liên kết với
        // một hồ sơ giảng viên.
        builder.HasOne<Lecturer>()
            .WithOne()
            .HasForeignKey<UserAccount>(u => u.LecturerId)
            .OnDelete(DeleteBehavior.NoAction);

        // ==========================================
        // 8. Unique Student and Lecturer
        // ==========================================

        // Mỗi StudentId chỉ được gắn với
        // tối đa một tài khoản.
        builder.HasIndex(u => u.StudentId)
            .IsUnique()
            .HasFilter("[StudentId] IS NOT NULL");

        // Mỗi LecturerId chỉ được gắn với
        // tối đa một tài khoản.
        builder.HasIndex(u => u.LecturerId)
            .IsUnique()
            .HasFilter("[LecturerId] IS NOT NULL");
    }
}
