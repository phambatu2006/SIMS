
using Microsoft.AspNetCore.Identity;
using SIMS.Application.Interfaces.Security;
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Infrastructure.Security;

public sealed class PasswordHasherService : IPasswordHasher
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly PasswordHasher<UserAccount> _passwordHasher;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public PasswordHasherService()
    {
        _passwordHasher = new PasswordHasher<UserAccount>();
    }

    // ==========================================
    // 3. Hash Password
    // ==========================================

    public string HashPassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new ArgumentException(
                "Password cannot be empty.",
                nameof(password));
        }

        var user = new UserAccount();

        return _passwordHasher.HashPassword(
            user,
            password);
    }

    // ==========================================
    // 4. Verify Password
    // ==========================================

    public bool VerifyPassword(
        string password,
        string passwordHash)
    {
        if (string.IsNullOrEmpty(password) ||
            string.IsNullOrWhiteSpace(passwordHash))
        {
            return false;
        }

        var user = new UserAccount();

        var result = _passwordHasher
            .VerifyHashedPassword(
                user,
                passwordHash,
                password);

        return result ==
                   PasswordVerificationResult.Success
               ||
               result ==
                   PasswordVerificationResult.SuccessRehashNeeded;
    }
}
