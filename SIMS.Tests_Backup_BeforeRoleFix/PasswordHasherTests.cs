
using SIMS.Application.Interfaces.Security;
using SIMS.Infrastructure.Security;

namespace SIMS.Tests;

public sealed class PasswordHasherTests
{
    // ==========================================
    // 1. Create Password Hasher
    // ==========================================

    private static IPasswordHasher CreateHasher()
    {
        return new PasswordHasherService();
    }

    // ==========================================
    // 2. Hash Password Successfully
    // ==========================================

    [Fact]
    public void HashPassword_ValidPassword_ReturnsHash()
    {
        var hasher = CreateHasher();

        const string password = "TestPassword123!";

        var hash = hasher.HashPassword(password);

        Assert.False(string.IsNullOrWhiteSpace(hash));

        Assert.NotEqual(password, hash);
    }

    // ==========================================
    // 3. Verify Correct Password
    // ==========================================

    [Fact]
    public void VerifyPassword_CorrectPassword_ReturnsTrue()
    {
        var hasher = CreateHasher();

        const string password = "SecurePassword123!";

        var hash = hasher.HashPassword(password);

        var result = hasher.VerifyPassword(
            password,
            hash);

        Assert.True(result);
    }

    // ==========================================
    // 4. Reject Incorrect Password
    // ==========================================

    [Fact]
    public void VerifyPassword_WrongPassword_ReturnsFalse()
    {
        var hasher = CreateHasher();

        var hash = hasher.HashPassword(
            "CorrectPassword123!");

        var result = hasher.VerifyPassword(
            "WrongPassword123!",
            hash);

        Assert.False(result);
    }

    // ==========================================
    // 5. Different Hashes For Same Password
    // ==========================================

    [Fact]
    public void HashPassword_SamePassword_ProducesDifferentHashes()
    {
        var hasher = CreateHasher();

        const string password = "MySecurePassword123!";

        var firstHash = hasher.HashPassword(password);

        var secondHash = hasher.HashPassword(password);

        Assert.NotEqual(firstHash, secondHash);

        Assert.True(
            hasher.VerifyPassword(password, firstHash));

        Assert.True(
            hasher.VerifyPassword(password, secondHash));
    }

    // ==========================================
    // 6. Reject Empty Password
    // ==========================================

    [Fact]
    public void HashPassword_EmptyPassword_ThrowsException()
    {
        var hasher = CreateHasher();

        Assert.Throws<ArgumentException>(
            () => hasher.HashPassword(""));
    }

    // ==========================================
    // 7. Reject Empty Password Hash
    // ==========================================

    [Fact]
    public void VerifyPassword_EmptyHash_ReturnsFalse()
    {
        var hasher = CreateHasher();

        var result = hasher.VerifyPassword(
            "TestPassword123!",
            "");

        Assert.False(result);
    }
}
