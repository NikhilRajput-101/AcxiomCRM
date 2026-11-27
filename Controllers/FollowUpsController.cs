using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using AcxiomCRM.Data;
using AcxiomCRM.Models;
using AcxiomCRM.Services;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = "Admin,Manager,SalesExecutive")]
public class FollowUpsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly CrmAccessService _access;

    public FollowUpsController(
        ApplicationDbContext context,
        CrmAccessService access)
    {
        _context = context;
        _access = access;
    }

    private async Task<IQueryable<FollowUp>> AllowedFollowUps()
    {
        var query = _context.FollowUps
            .Include(x => x.Customer)
            .Include(x => x.Lead)
            .Include(x => x.Opportunity)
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
                     ids.Contains(x.Lead.AssignedTo))) &&

                (x.OpportunityId == null ||
                    (x.Opportunity != null &&
                     x.Opportunity.AssignedTo != null &&
                     ids.Contains(x.Opportunity.AssignedTo) &&
                     x.Opportunity.Customer != null &&
                     x.Opportunity.Customer.AssignedTo != null &&
                     ids.Contains(x.Opportunity.Customer.AssignedTo) &&
                     (x.Opportunity.LeadId == null ||
                        (x.Opportunity.Lead != null &&
                         x.Opportunity.Lead.AssignedTo != null &&
                         ids.Contains(x.Opportunity.Lead.AssignedTo))))));
        }

        return query;
    }

    private async Task LoadDropdowns(FollowUp? followUp = null)
    {
        var customers = _context.Customers.AsQueryable();
        var leads = _context.Leads.AsQueryable();
        var opportunities = _context.Opportunities.AsQueryable();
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

            opportunities = opportunities.Where(x =>
                x.AssignedTo != null &&
                ids.Contains(x.AssignedTo) &&
                x.Customer != null &&
                x.Customer.AssignedTo != null &&
                ids.Contains(x.Customer.AssignedTo) &&
                (x.LeadId == null ||
                    (x.Lead != null &&
                     x.Lead.AssignedTo != null &&
                     ids.Contains(x.Lead.AssignedTo))));

            users = users.Where(x => ids.Contains(x.Id));
        }

        var userList = await users
            .OrderBy(x => x.Email)
            .ToListAsync();

        ViewData["CustomerId"] = new SelectList(
            await customers.OrderBy(x => x.CustomerName).ToListAsync(),
            "CustomerId",
            "CustomerName",
            followUp?.CustomerId);

        ViewData["LeadId"] = new SelectList(
            await leads.OrderBy(x => x.LeadName).ToListAsync(),
            "LeadId",
            "LeadName",
            followUp?.LeadId);

        ViewData["OpportunityId"] = new SelectList(
            await opportunities.OrderBy(x => x.OpportunityName).ToListAsync(),
            "OpportunityId",
            "OpportunityName",
            followUp?.OpportunityId);

        ViewData["AssignedTo"] = new SelectList(
            userList,
            "Id",
            "Email",
            followUp?.AssignedTo);

        ViewBag.UserEmails = userList.ToDictionary(
            x => x.Id,
            x => x.Email ?? x.UserName ?? x.Id);
    }

    private async Task LoadAssignedEmail(string? userId)
    {
        ViewBag.AssignedEmail = "Unassigned";

        if (!string.IsNullOrWhiteSpace(userId))
        {
            ViewBag.AssignedEmail = await _context.Users
                .Where(x => x.Id == userId)
                .Select(x => x.Email)
                .FirstOrDefaultAsync() ?? "Unknown User";
        }
    }

    public async Task<IActionResult> Index(
        string? search,
        string? status,
        string? assignedTo,
        string? followUpType,
        DateTime? date,
        DateTime? fromDate,
        DateTime? toDate,
        int? customerId,
        int? leadId,
        int? opportunityId,
        bool overdue = false)
    {
        var query = await AllowedFollowUps();

        await LoadDropdowns();

        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();

            query = query.Where(x =>
                x.Subject.Contains(search) ||
                x.FollowUpType.Contains(search) ||
                (x.Customer != null &&
                 x.Customer.CustomerName.Contains(search)) ||
                (x.Lead != null &&
                 x.Lead.LeadName.Contains(search)) ||
                (x.Opportunity != null &&
                 x.Opportunity.OpportunityName.Contains(search)));
        }

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.Status == status);

        if (!string.IsNullOrWhiteSpace(assignedTo))
            query = query.Where(x => x.AssignedTo == assignedTo);

        if (!string.IsNullOrWhiteSpace(followUpType))
            query = query.Where(x => x.FollowUpType == followUpType);

        if (customerId.HasValue)
            query = query.Where(x => x.CustomerId == customerId);

        if (leadId.HasValue)
            query = query.Where(x => x.LeadId == leadId);

        if (opportunityId.HasValue)
            query = query.Where(x => x.OpportunityId == opportunityId);

        if (date.HasValue)
        {
            var selectedDate = date.Value.Date;

            query = query.Where(x =>
                x.FollowUpDate.Date == selectedDate);
        }

        if (fromDate.HasValue &&
            toDate.HasValue &&
            fromDate.Value.Date > toDate.Value.Date)
        {
            ModelState.AddModelError("",
                "From date cannot be later than To date.");
        }

        if (!ModelState.IsValid)
            return View(new List<FollowUp>());

        if (fromDate.HasValue)
        {
            var start = fromDate.Value.Date;

            query = query.Where(x =>
                x.FollowUpDate >= start);
        }

        if (toDate.HasValue)
        {
            var end = toDate.Value.Date;

            query = query.Where(x =>
                x.FollowUpDate.Date <= end);
        }

        if (overdue)
        {
            var today = DateTime.Today;

            query = query.Where(x =>
                x.Status == "Planned" &&
                x.FollowUpDate < today);
        }

        var followUps = await query
            .AsNoTracking()
            .OrderBy(x => x.FollowUpDate)
            .ThenBy(x => x.FollowUpId)
            .ToListAsync();

        return View(followUps);
    }

    public async Task<IActionResult> Details(int? id)
    {
        var query = await AllowedFollowUps();

        var followUp = await query.FirstOrDefaultAsync(
            x => x.FollowUpId == id);

        if (followUp == null)
            return NotFound();

        await LoadAssignedEmail(followUp.AssignedTo);

        return View(followUp);
    }

    public async Task<IActionResult> Create()
    {
        var followUp = new FollowUp
        {
            AssignedTo = _access.GetUserId(User),
            FollowUpDate = DateTime.Today,
            Status = "Planned",
            FollowUpType = "Call"
        };

        await LoadDropdowns(followUp);

        return View(followUp);
    }

    private async Task ValidateFollowUp(
        FollowUp followUp,
        bool isCreate)
    {
        if (followUp.CustomerId == null &&
            followUp.LeadId == null &&
            followUp.OpportunityId == null)
        {
            ModelState.AddModelError("",
                "Select at least one customer, lead or opportunity.");
        }

        if (isCreate &&
            followUp.FollowUpDate.Date < DateTime.Today)
        {
            ModelState.AddModelError(
                "FollowUpDate",
                "Follow-up date cannot be in the past.");
        }

        if (string.IsNullOrWhiteSpace(followUp.AssignedTo) ||
            !await _context.Users.AnyAsync(x =>
                x.Id == followUp.AssignedTo) ||
            !await _access.CanAccessAsync(
                User, followUp.AssignedTo))
        {
            ModelState.AddModelError(
                "AssignedTo",
                "Invalid user assignment.");
        }

        if (followUp.CustomerId.HasValue)
        {
            var customer = await _context.Customers.FindAsync(
                followUp.CustomerId.Value);

            if (customer == null ||
                !await _access.CanAccessAsync(
                    User, customer.AssignedTo) ||
                customer.AssignedTo != followUp.AssignedTo)
            {
                ModelState.AddModelError(
                    "CustomerId",
                    "Invalid customer selection or assignment.");
            }
        }

        if (followUp.LeadId.HasValue)
        {
            var lead = await _context.Leads.FindAsync(
                followUp.LeadId.Value);

            if (lead == null ||
                !await _access.CanAccessAsync(
                    User, lead.AssignedTo) ||
                lead.AssignedTo != followUp.AssignedTo)
            {
                ModelState.AddModelError(
                    "LeadId",
                    "Invalid lead selection or assignment.");
            }
        }

        if (followUp.OpportunityId.HasValue)
        {
            var opportunity = await _context.Opportunities
                .Include(x => x.Customer)
                .Include(x => x.Lead)
                .FirstOrDefaultAsync(x =>
                    x.OpportunityId == followUp.OpportunityId.Value);

            if (opportunity == null ||
                !await _access.CanAccessAsync(
                    User, opportunity.AssignedTo) ||
                opportunity.AssignedTo != followUp.AssignedTo ||
                opportunity.Customer == null ||
                opportunity.Customer.AssignedTo != followUp.AssignedTo ||
                (opportunity.LeadId.HasValue &&
                 (opportunity.Lead == null ||
                  opportunity.Lead.AssignedTo != followUp.AssignedTo)))
            {
                ModelState.AddModelError(
                    "OpportunityId",
                    "Invalid opportunity selection or assignment.");
            }
            else
            {
                if (followUp.CustomerId.HasValue &&
                    followUp.CustomerId != opportunity.CustomerId)
                {
                    ModelState.AddModelError(
                        "CustomerId",
                        "Customer does not match the opportunity.");
                }

                if (followUp.LeadId.HasValue &&
                    followUp.LeadId != opportunity.LeadId)
                {
                    ModelState.AddModelError(
                        "LeadId",
                        "Lead does not match the opportunity.");
                }
            }
        }

        if (!new[] { "Call", "Meeting", "Email", "Task" }
            .Contains(followUp.FollowUpType))
        {
            ModelState.AddModelError(
                "FollowUpType",
                "Invalid follow-up type.");
        }

        if (!new[] { "Planned", "Completed", "Missed", "Cancelled" }
            .Contains(followUp.Status))
        {
            ModelState.AddModelError(
                "Status",
                "Invalid follow-up status.");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("CustomerId,LeadId,OpportunityId,Subject,FollowUpDate,FollowUpType,Remarks,AssignedTo")]
        FollowUp followUp)
    {
        followUp.Status = "Planned";

        ModelState.Remove(nameof(FollowUp.Status));

        if (User.IsInRole("SalesExecutive") ||
            string.IsNullOrWhiteSpace(followUp.AssignedTo))
        {
            followUp.AssignedTo = _access.GetUserId(User);
        }

        await ValidateFollowUp(followUp, true);

        if (ModelState.IsValid)
        {
            _context.FollowUps.Add(followUp);

            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Follow-up scheduled successfully.";

            return RedirectToAction(nameof(Index));
        }

        await LoadDropdowns(followUp);

        return View(followUp);
    }

    public async Task<IActionResult> Edit(int? id)
    {
        var query = await AllowedFollowUps();

        var followUp = await query.FirstOrDefaultAsync(
            x => x.FollowUpId == id);

        if (followUp == null)
            return NotFound();

        await LoadDropdowns(followUp);

        return View(followUp);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind("FollowUpId,CustomerId,LeadId,OpportunityId,Subject,FollowUpDate,FollowUpType,Remarks,Status,AssignedTo")]
        FollowUp input)
    {
        if (id != input.FollowUpId)
            return NotFound();

        var query = await AllowedFollowUps();

        var followUp = await query.FirstOrDefaultAsync(
            x => x.FollowUpId == id);

        if (followUp == null)
            return NotFound();

        if (User.IsInRole("SalesExecutive"))
            input.AssignedTo = followUp.AssignedTo;

        await ValidateFollowUp(input, false);

        if (input.Status == "Planned" &&
            input.FollowUpDate.Date < DateTime.Today &&
            (input.FollowUpDate.Date != followUp.FollowUpDate.Date ||
             followUp.Status != "Planned"))
        {
            ModelState.AddModelError(
                "FollowUpDate",
                "A rescheduled follow-up cannot have a past date.");
        }

        if (ModelState.IsValid)
        {
            followUp.CustomerId = input.CustomerId;
            followUp.LeadId = input.LeadId;
            followUp.OpportunityId = input.OpportunityId;
            followUp.Subject = input.Subject;
            followUp.FollowUpDate = input.FollowUpDate;
            followUp.FollowUpType = input.FollowUpType;
            followUp.Remarks = input.Remarks;
            followUp.Status = input.Status;
            followUp.AssignedTo = input.AssignedTo;

            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Follow-up updated successfully.";

            return RedirectToAction(nameof(Index));
        }

        await LoadDropdowns(input);

        return View(input);
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int? id)
    {
        var followUp = await _context.FollowUps
            .Include(x => x.Customer)
            .Include(x => x.Lead)
            .Include(x => x.Opportunity)
            .FirstOrDefaultAsync(x => x.FollowUpId == id);

        if (followUp == null)
            return NotFound();

        if (followUp.Status == "Cancelled")
        {
            TempData["Error"] =
                "This follow-up is already cancelled.";

            return RedirectToAction(nameof(Index));
        }

        await LoadAssignedEmail(followUp.AssignedTo);

        return View(followUp);
    }

    [HttpPost, ActionName("Delete")]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var followUp = await _context.FollowUps.FindAsync(id);

        if (followUp == null)
            return NotFound();

        if (followUp.Status == "Cancelled")
        {
            TempData["Error"] =
                "This follow-up is already cancelled.";

            return RedirectToAction(nameof(Index));
        }

        followUp.Status = "Cancelled";

        await _context.SaveChangesAsync();

        TempData["Success"] =
            "Follow-up cancelled successfully.";

        return RedirectToAction(nameof(Index));
    }
}