
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AcxiomCRM.Data;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = "Admin")]
public class AuditLogsController : Controller
{
    private readonly ApplicationDbContext _context;

    public AuditLogsController(
        ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search,
        string? actionType,
        string? module,
        DateTime? fromDate,
        DateTime? toDate,
        int page = 1)
    {
        var query = _context.AuditLogs
            .AsNoTracking()
            .AsQueryable();

        var users = await _context.Users
            .ToDictionaryAsync(
                x => x.Id,
                x => x.Email ?? "");

        ViewBag.UserEmails = users;

        ViewBag.Actions = await _context.AuditLogs
            .Select(x => x.Action)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync();

        ViewBag.Modules = await _context.AuditLogs
            .Select(x => x.EntityName)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var matchingIds = users
                .Where(x => x.Value.Contains(
                    search,
                    StringComparison.OrdinalIgnoreCase))
                .Select(x => x.Key)
                .ToList();

            query = query.Where(x =>
                (x.UserId != null &&
                 (matchingIds.Contains(x.UserId) ||
                  x.UserId.Contains(search))) ||
                (x.RecordId != null &&
                 x.RecordId.Contains(search)));
        }

        if (!string.IsNullOrWhiteSpace(actionType))
            query = query.Where(x =>
                x.Action == actionType);

        if (!string.IsNullOrWhiteSpace(module))
            query = query.Where(x =>
                x.EntityName == module);

        if (fromDate.HasValue)
            query = query.Where(x =>
                x.CreatedDate >= fromDate.Value.Date);

        if (toDate.HasValue)
        {
            var endDate = toDate.Value.Date.AddDays(1);

            query = query.Where(x =>
                x.CreatedDate < endDate);
        }

        const int pageSize = 25;

        var totalRecords = await query.CountAsync();

        var totalPages = Math.Max(
            1,
            (int)Math.Ceiling(
                totalRecords / (double)pageSize));

        page = Math.Clamp(page, 1, totalPages);

        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalRecords = totalRecords;

        var logs = await query
            .OrderByDescending(x => x.CreatedDate)
            .ThenByDescending(x => x.AuditLogId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return View(logs);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var log = await _context.AuditLogs
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.AuditLogId == id);

        if (log == null)
            return NotFound();

        return View(log);
    }
}
