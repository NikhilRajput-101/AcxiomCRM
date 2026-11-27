using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using AcxiomCRM.Data;

namespace AcxiomCRM.Services;

public class CrmAccessService
{
    private readonly ApplicationDbContext _context;

    public CrmAccessService(ApplicationDbContext context)
    {
        _context = context;
    }

    public string GetUserId(ClaimsPrincipal user)
    {
        return user.FindFirstValue(
            ClaimTypes.NameIdentifier) ?? "";
    }

    public async Task<List<string>> GetAllowedUserIdsAsync(
        ClaimsPrincipal user)
    {
        string userId = GetUserId(user);

        if (string.IsNullOrEmpty(userId))
            return new List<string>();

        var allowedIds = new List<string> { userId };

        if (user.IsInRole("Manager"))
        {
            var teamIds = await _context.TeamMembers
                .Where(x => x.ManagerId == userId)
                .Select(x => x.SalesExecutiveId)
                .ToListAsync();

            allowedIds.AddRange(teamIds);
        }

        return allowedIds.Distinct().ToList();
    }

    public async Task<bool> CanAccessAsync(
        ClaimsPrincipal user, string? assignedTo)
    {
        if (user.Identity?.IsAuthenticated != true)
            return false;

        if (user.IsInRole("Admin"))
            return true;

        if (!user.IsInRole("Manager") &&
            !user.IsInRole("SalesExecutive"))
            return false;

        if (string.IsNullOrEmpty(assignedTo))
            return false;

        var allowedIds = await GetAllowedUserIdsAsync(user);

        return allowedIds.Contains(assignedTo);
    }
}