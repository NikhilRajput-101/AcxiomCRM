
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

        ViewData["CustomerId"] = new SelectList(
            await customers.ToListAsync(),
            "CustomerId", "CustomerName",
            followUp?.CustomerId);

        ViewData["LeadId"] = new SelectList(
            await leads.ToListAsync(),
            "LeadId", "LeadName",
            followUp?.LeadId);

        ViewData["OpportunityId"] = new SelectList(
            await opportunities.ToListAsync(),
            "OpportunityId", "OpportunityName",
            followUp?.OpportunityId);

        ViewData["AssignedTo"] = new SelectList(
            await users.ToListAsync(),
            "Id", "Email",
            followUp?.AssignedTo);
    }

    public async Task<IActionResult> Index(
        string? search, string? status, DateTime? date)
    {
        var query = await AllowedFollowUps();

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(x =>
                x.Subject.Contains(search) ||
                x.FollowUpType.Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.Status == status);

        if (date.HasValue)
            query = query.Where(x =>
                x.FollowUpDate.Date == date.Value.Date);

        return View(await query
            .OrderBy(x => x.FollowUpDate)
            .ToListAsync());
    }

    public async Task<IActionResult> Details(int? id)
    {
        var query = await AllowedFollowUps();

        var followUp = await query.FirstOrDefaultAsync(
            x => x.FollowUpId == id);

        return followUp == null
            ? NotFound()
            : View(followUp);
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
        FollowUp followUp, bool isCreate)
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
                "AssignedTo", "Invalid user assignment.");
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
                    "CustomerId", "Invalid customer selection or assignment.");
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
                    "LeadId", "Invalid lead selection or assignment.");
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
                    "OpportunityId", "Invalid opportunity selection or assignment.");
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
                "FollowUpType", "Invalid follow-up type.");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("CustomerId,LeadId,OpportunityId,Subject,FollowUpDate,FollowUpType,Remarks,AssignedTo")]
        FollowUp followUp)
    {
        followUp.Status = "Planned";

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

        return followUp == null
            ? NotFound()
            : View(followUp);
    }

    [HttpPost, ActionName("Delete")]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var followUp = await _context.FollowUps.FindAsync(id);

        if (followUp == null)
            return NotFound();

        followUp.Status = "Cancelled";

        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }
}
