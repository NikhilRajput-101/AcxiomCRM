
using AcxiomCRM.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AcxiomCRM.Data;
using AcxiomCRM.Models;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = "Admin")]
public class AdminUsersController : Controller
{
    private readonly UserManager<IdentityUser> _userManager;
    private readonly ApplicationDbContext _context;

    public AdminUsersController(
        UserManager<IdentityUser> userManager,
        ApplicationDbContext context)
    {
        _userManager = userManager;
        _context = context;
    }

    // ==========================================
    // 1. DISPLAY, SEARCH AND FILTER USERS
    // ==========================================

    public async Task<IActionResult> Index(
        string? search,
        string? role)
    {
        var users = await _userManager.Users
            .OrderBy(x => x.Email)
            .ToListAsync();

        var result = new List<UserListViewModel>();

        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);

            result.Add(new UserListViewModel
            {
                Id = user.Id,
                Email = user.Email ?? "",
                Role = string.Join(", ", roles),

                IsLockedOut =
                    await _userManager.IsLockedOutAsync(user),

                IsActive = user.LockoutEnd == null ||
                    user.LockoutEnd.Value <
                    DateTimeOffset.UtcNow.AddYears(50)
            });
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            result = result.Where(x =>
                x.Email.Contains(
                    search,
                    StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        if (!string.IsNullOrWhiteSpace(role))
        {
            result = result.Where(x =>
                x.Role == role).ToList();
        }

        return View(result);
    }

    // ==========================================
    // 2. CREATE USER
    // ==========================================

    [HttpGet]
    public IActionResult Create()
    {
        return View(new CreateUserViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        CreateUserViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        if (model.Role != "Manager" &&
            model.Role != "SalesExecutive")
        {
            ModelState.AddModelError(
                nameof(model.Role),
                "Invalid user role.");

            return View(model);
        }

        model.Email = model.Email.Trim();

        var existingUser =
            await _userManager.FindByEmailAsync(model.Email);

        if (existingUser != null)
        {
            ModelState.AddModelError(
                nameof(model.Email),
                "A user with this email already exists.");

            return View(model);
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        var user = new IdentityUser
        {
            UserName = model.Email,
            Email = model.Email,
            EmailConfirmed = true,
            LockoutEnabled = true
        };

        var result = await _userManager.CreateAsync(
            user, model.Password);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(
                    string.Empty, error.Description);
            }

            return View(model);
        }

        var roleResult = await _userManager.AddToRoleAsync(
            user, model.Role);

        if (!roleResult.Succeeded)
        {
            foreach (var error in roleResult.Errors)
            {
                ModelState.AddModelError(
                    string.Empty, error.Description);
            }

            return View(model);
        }

        await transaction.CommitAsync();

        TempData["Success"] =
            "User account created successfully.";

        return RedirectToAction(nameof(Index));
    }

    // ==========================================
    // 3. DEACTIVATE USER
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Deactivate(string id)
    {
        var user = await _userManager.FindByIdAsync(id);

        if (user == null)
            return NotFound();

        if (user.Id == _userManager.GetUserId(User) ||
            await _userManager.IsInRoleAsync(user, "Admin"))
        {
            TempData["Error"] =
                "Administrator accounts cannot be deactivated.";

            return RedirectToAction(nameof(Index));
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        var enableResult =
            await _userManager.SetLockoutEnabledAsync(user, true);

        if (!enableResult.Succeeded)
        {
            TempData["Error"] =
                "Could not enable account lockout.";

            return RedirectToAction(nameof(Index));
        }

        var result = await _userManager.SetLockoutEndDateAsync(
            user,
            DateTimeOffset.UtcNow.AddYears(100));

        if (!result.Succeeded)
        {
            TempData["Error"] =
                "Account deactivation failed.";

            return RedirectToAction(nameof(Index));
        }

        var stampResult =
            await _userManager.UpdateSecurityStampAsync(user);

        if (!stampResult.Succeeded)
        {
            TempData["Error"] =
                "Could not invalidate existing sessions.";

            return RedirectToAction(nameof(Index));
        }

        await transaction.CommitAsync();

        TempData["Success"] =
            "User account deactivated successfully.";

        return RedirectToAction(nameof(Index));
    }

    // ==========================================
    // 4. ACTIVATE USER
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Activate(string id)
    {
        var user = await _userManager.FindByIdAsync(id);

        if (user == null)
            return NotFound();

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        var result = await _userManager.SetLockoutEndDateAsync(
            user, null);

        if (!result.Succeeded)
        {
            TempData["Error"] =
                "Account activation failed.";

            return RedirectToAction(nameof(Index));
        }

        var resetResult =
            await _userManager.ResetAccessFailedCountAsync(user);

        if (!resetResult.Succeeded)
        {
            TempData["Error"] =
                "Could not reset failed login attempts.";

            return RedirectToAction(nameof(Index));
        }

        var stampResult =
            await _userManager.UpdateSecurityStampAsync(user);

        if (!stampResult.Succeeded)
        {
            TempData["Error"] =
                "Could not update account security.";

            return RedirectToAction(nameof(Index));
        }

        await transaction.CommitAsync();

        TempData["Success"] =
            "User account activated successfully.";

        return RedirectToAction(nameof(Index));
    }

    // ==========================================
    // 5. CHANGE USER ROLE
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeRole(
        string id,
        string newRole)
    {
        if (newRole != "Manager" &&
            newRole != "SalesExecutive")
        {
            TempData["Error"] =
                "Invalid role selected.";

            return RedirectToAction(nameof(Index));
        }

        var user = await _userManager.FindByIdAsync(id);

        if (user == null)
            return NotFound();

        if (user.Id == _userManager.GetUserId(User) ||
            await _userManager.IsInRoleAsync(user, "Admin"))
        {
            TempData["Error"] =
                "Administrator roles cannot be changed.";

            return RedirectToAction(nameof(Index));
        }

        var currentRoles =
            await _userManager.GetRolesAsync(user);

        if (currentRoles.Count == 1 &&
            currentRoles.Contains(newRole))
        {
            TempData["Error"] =
                "The user already has this role.";

            return RedirectToAction(nameof(Index));
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        if (currentRoles.Count > 0)
        {
            var removeResult =
                await _userManager.RemoveFromRolesAsync(
                    user, currentRoles);

            if (!removeResult.Succeeded)
            {
                TempData["Error"] =
                    "Could not remove the existing role.";

                return RedirectToAction(nameof(Index));
            }
        }

        var addResult =
            await _userManager.AddToRoleAsync(
                user, newRole);

        if (!addResult.Succeeded)
        {
            TempData["Error"] =
                "Could not assign the new role.";

            return RedirectToAction(nameof(Index));
        }

        var teamAssignments = await _context.TeamMembers
            .Where(x =>
                x.ManagerId == user.Id ||
                x.SalesExecutiveId == user.Id)
            .ToListAsync();

        _context.TeamMembers.RemoveRange(teamAssignments);

        await _context.SaveChangesAsync();

        var stampResult =
            await _userManager.UpdateSecurityStampAsync(user);

        if (!stampResult.Succeeded)
        {
            TempData["Error"] =
                "Could not invalidate existing sessions.";

            return RedirectToAction(nameof(Index));
        }

        await transaction.CommitAsync();

        TempData["Success"] =
            $"User role changed successfully to {newRole}.";

        return RedirectToAction(nameof(Index));
    }

    // ==========================================
    // 6. RESET USER PASSWORD
    // ==========================================

    [HttpGet]
    public async Task<IActionResult> ResetPassword(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return BadRequest();

        var user = await _userManager.FindByIdAsync(id);

        if (user == null)
            return NotFound();

        if (await _userManager.IsInRoleAsync(user, "Admin"))
        {
            TempData["Error"] =
                "Administrator passwords cannot be reset here.";

            return RedirectToAction(nameof(Index));
        }

        return View(new ResetPasswordViewModel
        {
            Id = user.Id,
            Email = user.Email ?? ""
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(
        ResetPasswordViewModel model,
        [FromServices] AuditService auditService)
    {
        if (string.IsNullOrWhiteSpace(model.Id))
            return BadRequest();

        var user = await _userManager.FindByIdAsync(model.Id);

        if (user == null)
            return NotFound();

        if (await _userManager.IsInRoleAsync(user, "Admin"))
            return Forbid();

        model.Email = user.Email ?? "";

        if (!ModelState.IsValid)
            return View(model);

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        var token = await _userManager
            .GeneratePasswordResetTokenAsync(user);

        var result = await _userManager.ResetPasswordAsync(
            user,
            token,
            model.NewPassword);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(
                    string.Empty,
                    error.Description);
            }

            return View(model);
        }

        await auditService.LogAsync(
            action: "Password Reset",
            entityName: "User Management",
            recordId: user.Id,
            newValue: "Password reset by administrator",
            result: "Success");

        await transaction.CommitAsync();

        TempData["Success"] =
            "Password reset successfully. Existing sessions have been invalidated.";

        return RedirectToAction(nameof(Index));
    }
}
