
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using AcxiomCRM.Data;
using AcxiomCRM.Models;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = "Admin")]
public class TeamsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<IdentityUser> _userManager;

    public TeamsController(
        ApplicationDbContext context,
        UserManager<IdentityUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var managers = await _userManager
            .GetUsersInRoleAsync("Manager");

        var executives = await _userManager
            .GetUsersInRoleAsync("SalesExecutive");

        ViewBag.Managers = new SelectList(
            managers.Where(x =>
                x.LockoutEnd == null ||
                x.LockoutEnd.Value <
                DateTimeOffset.UtcNow.AddYears(50)),
            "Id", "Email");

        ViewBag.Executives = new SelectList(
            executives.Where(x =>
                x.LockoutEnd == null ||
                x.LockoutEnd.Value <
                DateTimeOffset.UtcNow.AddYears(50)),
            "Id", "Email");

        ViewBag.UserEmails = await _userManager.Users
            .ToDictionaryAsync(
                x => x.Id,
                x => x.Email ?? "");

        var teams = await _context.TeamMembers
            .OrderBy(x => x.ManagerId)
            .ToListAsync();

        return View(teams);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(
        string managerId,
        string salesExecutiveId)
    {
        if (string.IsNullOrWhiteSpace(managerId) ||
            string.IsNullOrWhiteSpace(salesExecutiveId))
        {
            TempData["Error"] =
                "Please select both users.";

            return RedirectToAction(nameof(Index));
        }

        var manager =
            await _userManager.FindByIdAsync(managerId);

        var executive =
            await _userManager.FindByIdAsync(salesExecutiveId);

        if (manager == null || executive == null ||
            manager.Id == executive.Id ||
            !await _userManager.IsInRoleAsync(manager, "Manager") ||
            !await _userManager.IsInRoleAsync(
                executive, "SalesExecutive"))
        {
            TempData["Error"] =
                "Invalid manager or sales executive.";

            return RedirectToAction(nameof(Index));
        }

        var inactiveThreshold =
            DateTimeOffset.UtcNow.AddYears(50);

        if (manager.LockoutEnd >= inactiveThreshold ||
            executive.LockoutEnd >= inactiveThreshold)
        {
            TempData["Error"] =
                "Inactive users cannot be assigned.";

            return RedirectToAction(nameof(Index));
        }

        var exists = await _context.TeamMembers
            .AnyAsync(x =>
                x.ManagerId == managerId &&
                x.SalesExecutiveId == salesExecutiveId);

        if (exists)
        {
            TempData["Error"] =
                "This team assignment already exists.";

            return RedirectToAction(nameof(Index));
        }

        _context.TeamMembers.Add(new TeamMember
        {
            ManagerId = managerId,
            SalesExecutiveId = salesExecutiveId
        });

        try
        {
            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Sales executive assigned successfully.";
        }
        catch (DbUpdateException)
        {
            TempData["Error"] =
                "Could not save the team assignment.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int id)
    {
        var assignment = await _context.TeamMembers
            .FindAsync(id);

        if (assignment == null)
            return NotFound();

        _context.TeamMembers.Remove(assignment);

        await _context.SaveChangesAsync();

        TempData["Success"] =
            "Team assignment removed successfully.";

        return RedirectToAction(nameof(Index));
    }
}
