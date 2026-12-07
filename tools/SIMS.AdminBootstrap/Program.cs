
using System.Data;
using Microsoft.EntityFrameworkCore;
using SIMS.Domain.IdentityAcademic;
using SIMS.Domain.Security;
using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Security;

// ==========================================
// 1. Security and Environment Checks
// ==========================================

if (args.Length != 1 ||
    args[0] != "--initialize-admin")
{
    Console.WriteLine(
        "Run with --initialize-admin to start setup.");
    return;
}

if (Environment.GetEnvironmentVariable(
        "ASPNETCORE_ENVIRONMENT") != "Development")
{
    Console.WriteLine(
        "Administrator setup is allowed only in Development.");
    return;
}

if (Console.IsInputRedirected)
{
    Console.WriteLine(
        "Interactive terminal input is required.");
    return;
}

var connectionString =
    Environment.GetEnvironmentVariable(
        "SIMS_BOOTSTRAP_CONNECTION");

if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.WriteLine(
        "SIMS_BOOTSTRAP_CONNECTION is not configured.");
    return;
}

// ==========================================
// 2. Configure Database
// ==========================================

var options = new DbContextOptionsBuilder<SIMSDbContext>()
    .UseSqlServer(connectionString)
    .Options;

await using var context = new SIMSDbContext(options);

try
{
    Console.WriteLine("SIMS Administrator Setup");
    Console.WriteLine("------------------------");

    // Confirm that no accounts currently exist.
    if (await context.UserAccounts.AnyAsync())
    {
        Console.WriteLine(
            "Setup refused: user accounts already exist.");
        return;
    }

    // ==========================================
    // 3. Read Administrator Credentials
    // ==========================================

    Console.Write("Administrator username: ");
    var username = Console.ReadLine()?.Trim();

    if (string.IsNullOrWhiteSpace(username) ||
        username.Length > 100)
    {
        Console.WriteLine("Invalid username.");
        return;
    }

    Console.Write("Password: ");
    var password = ReadHiddenPassword();

    Console.Write("Confirm password: ");
    var confirmation = ReadHiddenPassword();

    if (password.Length < 12 || password.Length > 128)
    {
        Console.WriteLine(
            "Password must contain 12 to 128 characters.");
        return;
    }

    if (password != confirmation)
    {
        Console.WriteLine("Passwords do not match.");
        return;
    }

    Console.Write(
        "Initialize the Administrator account? (yes/no): ");

    var confirmationText = Console.ReadLine();

    if (confirmationText != "yes")
    {
        Console.WriteLine("Setup cancelled.");
        return;
    }

    // ==========================================
    // 4. Begin Database Transaction
    // ==========================================

    await using var transaction =
        await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable);

    // Recheck inside the transaction.
    if (await context.UserAccounts.AnyAsync())
    {
        Console.WriteLine(
            "Setup refused: an account already exists.");

        await transaction.RollbackAsync();
        return;
    }

    // ==========================================
    // 5. Find Existing Administrator Role
    // ==========================================

    var administratorRole = await context.Roles
        .SingleOrDefaultAsync(
            r => r.RoleName == "Administrator");

    if (administratorRole == null)
    {
        Console.WriteLine(
            "Administrator role was not found.");

        await transaction.RollbackAsync();
        return;
    }

    // ==========================================
    // 6. Hash Password
    // ==========================================

    var passwordHasher = new PasswordHasherService();

    var passwordHash =
        passwordHasher.HashPassword(password);

    // ==========================================
    // 7. Create User Account
    // ==========================================

    var account = new UserAccount
    {
        Username = username,
        PasswordHash = passwordHash,
        IsLocked = false,
        Status = "Active",
        StudentId = null,
        LecturerId = null
    };

    context.UserAccounts.Add(account);

    await context.SaveChangesAsync();

    // SQL Server has generated account.UserId.

    // ==========================================
    // 8. Assign Administrator Role
    // ==========================================

    var assignment = new UserRoleAssignment
    {
        UserId = account.UserId,
        RoleId = administratorRole.RoleId,
        AssignedAt = DateTime.UtcNow,
        Status = "Active"
    };

    context.UserRoleAssignments.Add(assignment);

    await context.SaveChangesAsync();

    // ==========================================
    // 9. Commit Transaction
    // ==========================================

    await transaction.CommitAsync();

    Console.WriteLine();
    Console.WriteLine(
        "Administrator account created successfully.");

    Console.WriteLine(
        $"User ID: {account.UserId}");

    Console.WriteLine(
        $"Username: {account.Username}");

    Console.WriteLine(
        $"Role: {administratorRole.RoleName}");
}
catch (Exception ex)
{
    // Do not print database connection details
    // or secrets to the terminal.
    Console.WriteLine(
        $"Setup failed ({ex.GetType().Name}). No success confirmed.");

    Environment.ExitCode = 1;
}

// ==========================================
// 10. Hidden Password Input
// ==========================================

static string ReadHiddenPassword()
{
    var characters = new List<char>();

    while (true)
    {
        var key = Console.ReadKey(intercept: true);

        if (key.Key == ConsoleKey.Enter)
        {
            Console.WriteLine();
            break;
        }

        if (key.Key == ConsoleKey.Backspace)
        {
            if (characters.Count > 0)
            {
                characters.RemoveAt(characters.Count - 1);
            }

            continue;
        }

        if (!char.IsControl(key.KeyChar) &&
            characters.Count < 128)
        {
            characters.Add(key.KeyChar);
        }
    }

    return new string(characters.ToArray());
}
