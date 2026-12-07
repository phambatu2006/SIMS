
namespace SIMS.Application.Interfaces.Security;

public interface IPasswordHasher
{
    // Hash a plain-text password before storing it.
    string HashPassword(string password);

    // Verify a password against its stored hash.
    bool VerifyPassword(
        string password,
        string passwordHash);
}
