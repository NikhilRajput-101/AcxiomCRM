
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using AcxiomCRM.Data;
using AcxiomCRM.Models;
using AcxiomCRM.Services;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = "Admin,Manager,SalesExecutive")]
public class ActivitiesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly CrmAccessService _access;

    public ActivitiesController(
        ApplicationDbContext context,
        CrmAccessService access)
    {
        _context = context;
        _access = access;
    }

    private async Task<IQueryable<Activity>> AllowedActivities()
    {
        var query = _context.Activities
            .Include(x => x.Customer)
            .Include(x => x.Lead)
            .AsQueryable();

        if (!User.IsInRole("Admin"))
        {
            var ids = await _access.GetAllowedUserIdsAsync(User);

            query = query.Where(x =>
                x.AssignedTo != null &&
                ids.Contains(x.AssignedTo) &&

                (x.CustomerId == null ||
                    (x.Customer != null &&
                     x.Customer.AssignedTo != null &&
                     ids.Contains(x.Customer.AssignedTo))) &&

                (x.LeadId == null ||
                    (x.Lead != null &&
                     x.Lead.AssignedTo != null &&
                     ids.Contains(x.Lead.AssignedTo))));
        }

        return query;
    }

    private async Task LoadDropdowns(Activity? activity = null)
    {
        var customers = _context.Customers.AsQueryable();
        var leads = _context.Leads.AsQueryable();
        var users = _context.Users.AsQueryable();

        if (!User.IsInRole("Admin"))
        {
            var ids = await _access.GetAllowedUserIdsAsync(User);

            customers = customers.Where(x =>
                x.AssignedTo != null &&
                ids.Contains(x.AssignedTo));

            leads = leads.Where(x =>
                x.AssignedTo != null &&
                ids.Contains(x.AssignedTo));

            users = users.Where(x => ids.Contains(x.Id));
        }

        ViewData["CustomerId"] = new SelectList(
            await customers.ToListAsync(),
            "CustomerId", "CustomerName",
            activity?.CustomerId);

        ViewData["LeadId"] = new SelectList(
            await leads.ToListAsync(),
            "LeadId", "LeadName",
            activity?.LeadId);

        ViewData["AssignedTo"] = new SelectList(
            await users.ToListAsync(),
            "Id", "Email",
            activity?.AssignedTo);
    }

    public async Task<IActionResult> Index(
        string? search, string? type,
        string? status, DateTime? date)
    {
        var query = await AllowedActivities();

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(x =>
                x.Subject.Contains(search) ||
                (x.Description != null &&
                 x.Description.Contains(search)));
        }

        if (!string.IsNullOrWhiteSpace(type))
            query = query.Where(x => x.ActivityType == type);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.Status == status);

        if (date.HasValue)
            query = query.Where(x =>
                x.ActivityDate.Date == date.Value.Date);

        return View(await query
            .OrderByDescending(x => x.ActivityDate)
            .ToListAsync());
    }

    public async Task<IActionResult> Details(int? id)
    {
        var query = await AllowedActivities();

        var activity = await query.FirstOrDefaultAsync(
            x => x.ActivityId == id);

        return activity == null
            ? NotFound()
            : View(activity);
    }

    public async Task<IActionResult> Create()
    {
        var activity = new Activity
        {
            AssignedTo = _access.GetUserId(User),
            ActivityDate = DateTime.Today,
            ActivityType = "Call",
            Status = "Pending"
        };

        await LoadDropdowns(activity);

        return View(activity);
    }

    private async Task ValidateActivity(Activity activity)
    {
        if (activity.CustomerId == null &&
            activity.LeadId == null)
        {
            ModelState.AddModelError("",
                "Select at least one customer or lead.");
        }

        if (string.IsNullOrWhiteSpace(activity.AssignedTo) ||
            !await _context.Users.AnyAsync(x =>
                x.Id == activity.AssignedTo) ||
            !await _access.CanAccessAsync(
                User, activity.AssignedTo))
        {
            ModelState.AddModelError(
                "AssignedTo", "Invalid user assignment.");
        }

        if (activity.CustomerId.HasValue)
        {
            var customer = await _context.Customers.FindAsync(
                activity.CustomerId.Value);

            if (customer == null ||
                !await _access.CanAccessAsync(
                    User, customer.AssignedTo) ||
                customer.AssignedTo != activity.AssignedTo)
            {
                ModelState.AddModelError(
                    "CustomerId",
                    "Invalid customer selection or assignment.");
            }
        }

        if (activity.LeadId.HasValue)
        {
            var lead = await _context.Leads.FindAsync(
                activity.LeadId.Value);

            if (lead == null ||
                !await _access.CanAccessAsync(
                    User, lead.AssignedTo) ||
                lead.AssignedTo != activity.AssignedTo)
            {
                ModelState.AddModelError(
                    "LeadId",
                    "Invalid lead selection or assignment.");
            }
        }

        if (!new[] { "Call", "Meeting", "Email", "Task" }
            .Contains(activity.ActivityType))
        {
            ModelState.AddModelError(
                "ActivityType", "Invalid activity type.");
        }

        if (!new[] { "Pending", "Completed", "Cancelled" }
            .Contains(activity.Status))
        {
            ModelState.AddModelError(
                "Status", "Invalid activity status.");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("ActivityType,Subject,Description,ActivityDate,CustomerId,LeadId,AssignedTo,Status")]
        Activity activity)
    {
        if (User.IsInRole("SalesExecutive") ||
            string.IsNullOrWhiteSpace(activity.AssignedTo))
        {
            activity.AssignedTo = _access.GetUserId(User);
        }

        await ValidateActivity(activity);

        if (ModelState.IsValid)
        {
            _context.Activities.Add(activity);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        await LoadDropdowns(activity);

        return View(activity);
    }

    public async Task<IActionResult> Edit(int? id)
    {
        var query = await AllowedActivities();

        var activity = await query.FirstOrDefaultAsync(
            x => x.ActivityId == id);

        if (activity == null)
            return NotFound();

        await LoadDropdowns(activity);

        return View(activity);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind("ActivityId,ActivityType,Subject,Description,ActivityDate,CustomerId,LeadId,AssignedTo,Status")]
        Activity input)
    {
        if (id != input.ActivityId)
            return NotFound();

        var query = await AllowedActivities();

        var activity = await query.FirstOrDefaultAsync(
            x => x.ActivityId == id);

        if (activity == null)
            return NotFound();

        if (User.IsInRole("SalesExecutive"))
            input.AssignedTo = activity.AssignedTo;

        await ValidateActivity(input);

        if (ModelState.IsValid)
        {
            activity.ActivityType = input.ActivityType;
            activity.Subject = input.Subject;
            activity.Description = input.Description;
            activity.ActivityDate = input.ActivityDate;
            activity.CustomerId = input.CustomerId;
            activity.LeadId = input.LeadId;
            activity.AssignedTo = input.AssignedTo;
            activity.Status = input.Status;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        await LoadDropdowns(input);

        return View(input);
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int? id)
    {
        var activity = await _context.Activities
            .Include(x => x.Customer)
            .Include(x => x.Lead)
            .FirstOrDefaultAsync(x => x.ActivityId == id);

        return activity == null
            ? NotFound()
            : View(activity);
    }

    [HttpPost, ActionName("Delete")]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var activity = await _context.Activities.FindAsync(id);

        if (activity == null)
            return NotFound();

        activity.Status = "Cancelled";

        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }
}
