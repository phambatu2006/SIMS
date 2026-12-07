using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.RateLimiting;

using SIMS.Application.Contracts.Accounts;
using SIMS.Application.Contracts.Authentication;
using SIMS.Application.Interfaces.Services;

using AppAuthenticationService =
    SIMS.Application.Interfaces.Services.IAuthenticationService;

namespace SIMS.Web.Controllers;

public sealed class AccountController : Controller
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly AppAuthenticationService
        _authenticationService;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public AccountController(
        AppAuthenticationService authenticationService)
    {
        _authenticationService = authenticationService
            ?? throw new ArgumentNullException(
                nameof(authenticationService));
    }

    // ==========================================
    // 3. GET: /Account/Login
    // ==========================================

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }

        ViewData["ReturnUrl"] = returnUrl;

        return View(new LoginRequest());
    }

    // ==========================================
    // 4. POST: /Account/Login
    // ==========================================

    [AllowAnonymous]
    [HttpPost]
    [EnableRateLimiting("login")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(
        LoginRequest request,
        string? returnUrl,
        CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }

        ViewData["ReturnUrl"] = returnUrl;

        if (!ModelState.IsValid)
        {
            return View(request);
        }

        var result = await _authenticationService
            .LoginAsync(request, cancellationToken);

        if (!result.IsSuccess ||
            !result.UserId.HasValue ||
            result.UserId.Value <= 0 ||
            string.IsNullOrWhiteSpace(result.Username) ||
            string.IsNullOrWhiteSpace(result.SecurityStamp))
        {
            ModelState.AddModelError(
                string.Empty,
                "Invalid username or password.");

            return View(request);
        }

        var claims = new List<Claim>
        {
            new Claim(
                ClaimTypes.NameIdentifier,
                result.UserId.Value.ToString()),

            new Claim(
                ClaimTypes.Name,
                result.Username),

            // Store the stamp in the protected authentication cookie.
            // It will be compared with SIMSDB during cookie validation.
            new Claim(
                "SecurityStamp",
                result.SecurityStamp!)
        };

        foreach (var permission in result.Permissions
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Distinct(StringComparer.Ordinal))
        {
            claims.Add(
                new Claim("Permission", permission));
        }

        var identity = new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme);

        var principal = new ClaimsPrincipal(identity);

        var issuedAt = DateTimeOffset.UtcNow;

        var properties = new AuthenticationProperties
        {
            IsPersistent = false,
            AllowRefresh = true,
            IssuedUtc = issuedAt,
            ExpiresUtc = issuedAt.AddMinutes(30)
        };

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            properties);

        if (!string.IsNullOrWhiteSpace(returnUrl) &&
            Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToAction("Index", "Home");
    }

    // ==========================================
    // 5. POST: /Account/Logout
    // ==========================================

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(
            CookieAuthenticationDefaults.AuthenticationScheme);

        return RedirectToAction("Login", "Account");
    }

    // ==========================================
    // 6. GET: /Account/AccessDenied
    // ==========================================

    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }

    // ==========================================
    // 7. GET: /Account
    // ==========================================

    [HttpGet]
    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> Index(
        [FromServices] IUserAccountService userAccountService,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userAccountService);

        var accounts = await userAccountService
            .GetAllAsync(cancellationToken);

        return View(accounts);
    }

    // ==========================================
    // 8. GET: /Account/Details/1
    // ==========================================

    [HttpGet]
    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> Details(
        int id,
        [FromServices] IUserAccountService userAccountService,
        [FromServices] IUserRoleAssignmentService roleService,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userAccountService);
        ArgumentNullException.ThrowIfNull(roleService);

        if (id <= 0)
        {
            return BadRequest();
        }

        var account = await userAccountService
            .GetByIdAsync(id, cancellationToken);

        if (account == null)
        {
            return NotFound();
        }

        var assignedRoles = await roleService
            .GetActiveRolesByUserIdAsync(
                id,
                cancellationToken);

        ViewData["AssignedRoles"] = assignedRoles;

        return View(account);
    }

    // ==========================================
    // 9. GET: /Account/Create
    // ==========================================

    [HttpGet]
    [Authorize(Policy = "users.manage")]
    public IActionResult Create()
    {
        return View(new CreateUserAccountRequest
        {
            Status = "Active"
        });
    }

    // ==========================================
    // 10. POST: /Account/Create
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> Create(
        CreateUserAccountRequest request,
        [FromServices] IUserAccountService userAccountService,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userAccountService);

        if (request.StudentId.HasValue ||
            request.LecturerId.HasValue)
        {
            ModelState.AddModelError(
                string.Empty,
                "Student and Lecturer profile linking " +
                "is not available in this step.");
        }

        if (request.Status != "Active" &&
            request.Status != "Inactive")
        {
            ModelState.AddModelError(
                nameof(request.Status),
                "Invalid account status.");
        }

        if (!ModelState.IsValid)
        {
            return View(request);
        }

        try
        {
            var account = await userAccountService
                .CreateAsync(request, cancellationToken);

            TempData["SuccessMessage"] =
                $"Account {account.Username} " +
                "was created successfully.";

            return RedirectToAction(
                nameof(Details),
                new { id = account.UserId });
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            return View(request);
        }
    }

    // ==========================================
    // 11. GET: /Account/AssignRole/1
    // ==========================================

    [HttpGet]
    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> AssignRole(
        int id,
        [FromServices] IUserAccountService userAccountService,
        [FromServices] IUserRoleAssignmentService roleService,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userAccountService);
        ArgumentNullException.ThrowIfNull(roleService);

        if (id <= 0)
        {
            return BadRequest();
        }

        var account = await userAccountService
            .GetByIdAsync(id, cancellationToken);

        if (account == null)
        {
            return NotFound();
        }

        await LoadRoleOptionsAsync(
            roleService,
            cancellationToken);

        ViewData["AccountUsername"] = account.Username;

        return View(new AssignUserRoleRequest
        {
            UserId = account.UserId
        });
    }

    // ==========================================
    // 12. POST: /Account/AssignRole/1
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> AssignRole(
        int id,
        AssignUserRoleRequest request,
        [FromServices] IUserAccountService userAccountService,
        [FromServices] IUserRoleAssignmentService roleService,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userAccountService);
        ArgumentNullException.ThrowIfNull(roleService);

        if (id <= 0)
        {
            return BadRequest();
        }

        if (request.UserId != id)
        {
            return BadRequest(
                "Account ID does not match the request.");
        }

        var account = await userAccountService
            .GetByIdAsync(id, cancellationToken);

        if (account == null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            await LoadRoleOptionsAsync(
                roleService,
                cancellationToken);

            ViewData["AccountUsername"] = account.Username;

            return View(request);
        }

        try
        {
            await roleService.AssignRoleAsync(
                request,
                cancellationToken);

            TempData["SuccessMessage"] =
                $"Role assigned to {account.Username} successfully.";

            return RedirectToAction(
                nameof(Details),
                new { id = account.UserId });
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            await LoadRoleOptionsAsync(
                roleService,
                cancellationToken);

            ViewData["AccountUsername"] = account.Username;

            return View(request);
        }
    }

    // ==========================================
    // 13. Helper: Load Role Dropdown
    // ==========================================

    private async Task LoadRoleOptionsAsync(
        IUserRoleAssignmentService roleService,
        CancellationToken cancellationToken)
    {
        var roles = await roleService
            .GetAllRolesAsync(cancellationToken);

        ViewData["RoleOptions"] = roles
            .Select(role => new SelectListItem
            {
                Value = role.RoleId.ToString(),
                Text = role.RoleName
            })
            .ToList();
    }

    // ==========================================
    // 14. GET: /Account/RevokeRole/2
    //     ?assignmentId=10
    // ==========================================

    [HttpGet]
    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> RevokeRole(
        int id,
        long assignmentId,
        [FromServices] IUserAccountService userAccountService,
        [FromServices] IUserRoleAssignmentService roleService,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userAccountService);
        ArgumentNullException.ThrowIfNull(roleService);

        // Validate route and assignment IDs.
        if (id <= 0 || assignmentId <= 0)
        {
            return BadRequest();
        }

        // Check account exists.
        var account = await userAccountService
            .GetByIdAsync(id, cancellationToken);

        if (account == null)
        {
            return NotFound();
        }

        // Find the active assignment belonging
        // to the selected account.
        var assignedRoles = await roleService
            .GetActiveRolesByUserIdAsync(
                id,
                cancellationToken);

        var selectedRole = assignedRoles
            .FirstOrDefault(role =>
                role.AssignmentId == assignmentId);

        if (selectedRole == null)
        {
            return NotFound();
        }

        ViewData["AccountUsername"] = account.Username;
        ViewData["RoleName"] = selectedRole.RoleName;

        return View(new RevokeUserRoleRequest
        {
            UserId = id,
            AssignmentId = assignmentId
        });
    }

    // ==========================================
    // 15. POST: /Account/RevokeRole/2
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> RevokeRole(
        int id,
        RevokeUserRoleRequest request,
        [FromServices] IUserAccountService userAccountService,
        [FromServices] IUserRoleAssignmentService roleService,
        [FromServices] IRoleRevocationService revocationService,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userAccountService);
        ArgumentNullException.ThrowIfNull(roleService);
        ArgumentNullException.ThrowIfNull(revocationService);

        // Step 1: Check route and form IDs.
        if (id <= 0 || request.UserId != id)
        {
            return BadRequest(
                "Invalid or mismatched account ID.");
        }

        // Step 2: Check account exists.
        var account = await userAccountService
            .GetByIdAsync(id, cancellationToken);

        if (account == null)
        {
            return NotFound();
        }

        // Step 3: Validate form data.
        if (!ModelState.IsValid)
        {
            await LoadRevokeRoleViewDataAsync(
                id,
                request.AssignmentId,
                account.Username,
                roleService,
                cancellationToken);

            return View(request);
        }

        try
        {
            // Step 4: Revoke via Application Service.
            // Administrator protection and transaction
            // are handled by the Service.
            await revocationService.RevokeRoleAsync(
                request,
                cancellationToken);

            // Step 5: Display success message.
            TempData["SuccessMessage"] =
                $"Role revoked from {account.Username} successfully.";

            // Step 6: Return to Account Details.
            return RedirectToAction(
                nameof(Details),
                new { id = account.UserId });
        }
        catch (ValidationException ex)
        {
            // Example: Last Administrator protection.
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            await LoadRevokeRoleViewDataAsync(
                id,
                request.AssignmentId,
                account.Username,
                roleService,
                cancellationToken);

            return View(request);
        }
    }

    // ==========================================
    // 16. Helper: Load Revoke Role Details
    // ==========================================

    private async Task LoadRevokeRoleViewDataAsync(
        int userId,
        long assignmentId,
        string username,
        IUserRoleAssignmentService roleService,
        CancellationToken cancellationToken)
    {
        var assignedRoles = await roleService
            .GetActiveRolesByUserIdAsync(
                userId,
                cancellationToken);

        var selectedRole = assignedRoles
            .FirstOrDefault(role =>
                role.AssignmentId == assignmentId);

        ViewData["AccountUsername"] = username;
        ViewData["RoleName"] =
            selectedRole?.RoleName ?? "Unavailable Role";
    }

    // ==========================================
    // 17. POST: /Account/Lock/2
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> Lock(
        int id,
        [FromServices] IUserAccountLockService lockService,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lockService);

        if (id <= 0)
        {
            return BadRequest();
        }

        try
        {
            await lockService.LockAsync(id, cancellationToken);

            TempData["SuccessMessage"] =
                "Account locked successfully.";
        }
        catch (ValidationException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    // ==========================================
    // 18. POST: /Account/Unlock/2
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> Unlock(
        int id,
        [FromServices] IUserAccountLockService lockService,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lockService);

        if (id <= 0)
        {
            return BadRequest();
        }

        try
        {
            await lockService.UnlockAsync(id, cancellationToken);

            TempData["SuccessMessage"] =
                "Account unlocked successfully.";
        }
        catch (ValidationException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }


    // ==========================================
    // 19. POST: /Account/Activate/2
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> Activate(
        int id,
        [FromServices] IUserAccountActivationService activationService,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(activationService);

        if (id <= 0)
        {
            return BadRequest();
        }

        try
        {
            await activationService.ActivateAsync(
                id,
                cancellationToken);

            TempData["SuccessMessage"] =
                "Account activated successfully.";
        }
        catch (ValidationException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    // ==========================================
    // 20. POST: /Account/Deactivate/2
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> Deactivate(
        int id,
        [FromServices] IUserAccountActivationService activationService,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(activationService);

        if (id <= 0)
        {
            return BadRequest();
        }

        try
        {
            await activationService.DeactivateAsync(
                id,
                cancellationToken);

            TempData["SuccessMessage"] =
                "Account deactivated successfully.";
        }
        catch (ValidationException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }


    // ==========================================
    // 21. GET: /Account/Edit/2
    // ==========================================

    [HttpGet]
    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> Edit(
        int id,
        [FromServices] IUserAccountService userAccountService,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userAccountService);

        if (id <= 0)
        {
            return BadRequest();
        }

        var account = await userAccountService.GetByIdAsync(
            id,
            cancellationToken);

        if (account == null)
        {
            return NotFound();
        }

        return View(new EditUserAccountRequest
        {
            UserId = account.UserId,
            Username = account.Username
        });
    }

    // ==========================================
    // 22. POST: /Account/Edit/2
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> Edit(
        int id,
        EditUserAccountRequest request,
        [FromServices] IUserAccountService userAccountService,
        [FromServices] IUserAccountEditService editService,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userAccountService);
        ArgumentNullException.ThrowIfNull(editService);

        if (id <= 0 || request.UserId != id)
        {
            return BadRequest("Invalid or mismatched account ID.");
        }

        var account = await userAccountService.GetByIdAsync(
            id,
            cancellationToken);

        if (account == null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return View(request);
        }

        try
        {
            await editService.UpdateAsync(request, cancellationToken);

            TempData["SuccessMessage"] =
                "Account username updated successfully.";

            return RedirectToAction(nameof(Details), new { id });
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(request);
        }
    }

    // ==========================================
    // 23. GET: /Account/ResetPassword/2
    // ==========================================

    [HttpGet]
    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> ResetPassword(
        int id,
        [FromServices] IUserAccountService userAccountService,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userAccountService);

        if (id <= 0)
        {
            return BadRequest();
        }

        var account = await userAccountService.GetByIdAsync(
            id,
            cancellationToken);

        if (account == null)
        {
            return NotFound();
        }

        ViewData["AccountUsername"] = account.Username;

        return View(new ResetUserAccountPasswordRequest
        {
            UserId = account.UserId
        });
    }

    // ==========================================
    // 24. POST: /Account/ResetPassword/2
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> ResetPassword(
        int id,
        ResetUserAccountPasswordRequest request,
        [FromServices] IUserAccountService userAccountService,
        [FromServices] IUserAccountPasswordResetService resetService,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userAccountService);
        ArgumentNullException.ThrowIfNull(resetService);

        if (id <= 0 || request.UserId != id)
        {
            return BadRequest("Invalid or mismatched account ID.");
        }

        var account = await userAccountService.GetByIdAsync(
            id,
            cancellationToken);

        if (account == null)
        {
            return NotFound();
        }

        ViewData["AccountUsername"] = account.Username;

        if (!ModelState.IsValid)
        {
            // Do not expose a submitted password in a response.
            request.NewPassword = string.Empty;
            request.ConfirmPassword = string.Empty;
            return View(request);
        }

        try
        {
            await resetService.ResetPasswordAsync(
                request,
                cancellationToken);

            TempData["SuccessMessage"] =
                "Account password reset successfully.";

            return RedirectToAction(nameof(Details), new { id });
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            request.NewPassword = string.Empty;
            request.ConfirmPassword = string.Empty;
            return View(request);
        }
    }
}
