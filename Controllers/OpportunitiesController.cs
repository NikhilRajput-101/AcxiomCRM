
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using AcxiomCRM.Data;
using AcxiomCRM.Models;
using AcxiomCRM.Services;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = "Admin,Manager,SalesExecutive")]
public class OpportunitiesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly CrmAccessService _access;

    public OpportunitiesController(
        ApplicationDbContext context,
        CrmAccessService access)
    {
        _context = context;
        _access = access;
    }

    private async Task<IQueryable<Opportunity>> AllowedOpportunities()
    {
        var query = _context.Opportunities
            .Include(x => x.Customer)
            .Include(x => x.Lead)
            .AsQueryable();

        if (!User.IsInRole("Admin"))
        {
            var ids = await _access.GetAllowedUserIdsAsync(User);

            query = query.Where(x =>
                x.AssignedTo != null &&
                ids.Contains(x.AssignedTo) &&
                x.Customer != null &&
                x.Customer.AssignedTo != null &&
                ids.Contains(x.Customer.AssignedTo) &&
                (x.LeadId == null ||
                    (x.Lead != null &&
                     x.Lead.AssignedTo != null &&
                     ids.Contains(x.Lead.AssignedTo))));
        }

        return query;
    }

    private async Task LoadDropdowns(Opportunity? opportunity = null)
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
            opportunity?.CustomerId);

        ViewData["LeadId"] = new SelectList(
            await leads.ToListAsync(),
            "LeadId", "LeadName",
            opportunity?.LeadId);

        ViewData["AssignedTo"] = new SelectList(
            await users.ToListAsync(),
            "Id", "Email",
            opportunity?.AssignedTo);
    }

    public async Task<IActionResult> Index(
        string? search, string? stage, string? status)
    {
        var query = await AllowedOpportunities();

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(x =>
                x.OpportunityName.Contains(search) ||
                (x.Customer != null &&
                 x.Customer.CustomerName.Contains(search)));
        }

        if (!string.IsNullOrWhiteSpace(stage))
            query = query.Where(x => x.Stage == stage);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.Status == status);

        return View(await query
            .OrderByDescending(x => x.CreatedDate)
            .ToListAsync());
    }

    public async Task<IActionResult> Details(int? id)
    {
        var query = await AllowedOpportunities();

        var opportunity = await query.FirstOrDefaultAsync(
            x => x.OpportunityId == id);

        return opportunity == null
            ? NotFound()
            : View(opportunity);
    }

    public async Task<IActionResult> Create()
    {
        var opportunity = new Opportunity
        {
            AssignedTo = _access.GetUserId(User),
            ExpectedCloseDate = DateTime.Today.AddDays(7),
            Stage = "Qualification",
            Status = "Open"
        };

        await LoadDropdowns(opportunity);

        return View(opportunity);
    }

    private async Task ValidateOpportunity(Opportunity opportunity)
    {
        var customer = await _context.Customers.FindAsync(
            opportunity.CustomerId);

        if (customer == null ||
            !await _access.CanAccessAsync(
                User, customer.AssignedTo))
        {
            ModelState.AddModelError(
                "CustomerId", "Invalid customer selection.");
        }

        Lead? lead = null;

        if (opportunity.LeadId.HasValue)
        {
            lead = await _context.Leads.FindAsync(
                opportunity.LeadId.Value);

            if (lead == null ||
                !await _access.CanAccessAsync(
                    User, lead.AssignedTo))
            {
                ModelState.AddModelError(
                    "LeadId", "Invalid lead selection.");
            }
        }

        if (string.IsNullOrWhiteSpace(opportunity.AssignedTo) ||
            !await _context.Users.AnyAsync(x =>
                x.Id == opportunity.AssignedTo) ||
            !await _access.CanAccessAsync(
                User, opportunity.AssignedTo))
        {
            ModelState.AddModelError(
                "AssignedTo", "Invalid user assignment.");
        }
        else
        {
            // Ensure the assigned user can access linked records.
            if (customer != null &&
                customer.AssignedTo != opportunity.AssignedTo)
            {
                ModelState.AddModelError(
                    "AssignedTo",
                    "Opportunity and customer must have the same assigned user.");
            }

            if (lead != null &&
                lead.AssignedTo != opportunity.AssignedTo)
            {
                ModelState.AddModelError(
                    "LeadId",
                    "Lead must belong to the assigned user.");
            }
        }

        opportunity.Status = opportunity.Stage switch
        {
            "Won" => "Won",
            "Lost" => "Lost",
            _ => "Open"
        };

        ModelState.Remove(nameof(Opportunity.Status));

        if (opportunity.Stage == "Won")
            opportunity.Probability = 100;

        if (opportunity.Stage == "Lost")
            opportunity.Probability = 0;

        if (opportunity.Amount <= 0)
        {
            ModelState.AddModelError(
                "Amount", "Amount must be greater than zero.");
        }

        if (opportunity.Probability < 0 ||
            opportunity.Probability > 100)
        {
            ModelState.AddModelError(
                "Probability", "Probability must be between 0 and 100.");
        }

        if (opportunity.Status == "Open" &&
            opportunity.ExpectedCloseDate.Date < DateTime.Today)
        {
            ModelState.AddModelError(
                "ExpectedCloseDate",
                "Expected close date cannot be in the past.");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("OpportunityName,CustomerId,LeadId,Amount,Stage,Probability,ExpectedCloseDate,AssignedTo,Source,Notes")]
        Opportunity opportunity)
    {
        opportunity.CreatedDate = DateTime.Now;

        if (User.IsInRole("SalesExecutive") ||
            string.IsNullOrWhiteSpace(opportunity.AssignedTo))
        {
            opportunity.AssignedTo = _access.GetUserId(User);
        }

        await ValidateOpportunity(opportunity);

        if (ModelState.IsValid)
        {
            _context.Opportunities.Add(opportunity);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        await LoadDropdowns(opportunity);

        return View(opportunity);
    }

    public async Task<IActionResult> Edit(int? id)
    {
        var query = await AllowedOpportunities();

        var opportunity = await query.FirstOrDefaultAsync(
            x => x.OpportunityId == id);

        if (opportunity == null)
            return NotFound();

        await LoadDropdowns(opportunity);

        return View(opportunity);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind("OpportunityId,OpportunityName,CustomerId,LeadId,Amount,Stage,Probability,ExpectedCloseDate,AssignedTo,Source,Notes")]
        Opportunity input)
    {
        if (id != input.OpportunityId)
            return NotFound();

        var query = await AllowedOpportunities();

        var opportunity = await query.FirstOrDefaultAsync(
            x => x.OpportunityId == id);

        if (opportunity == null)
            return NotFound();

        if (User.IsInRole("SalesExecutive"))
            input.AssignedTo = opportunity.AssignedTo;

        await ValidateOpportunity(input);

        if (ModelState.IsValid)
        {
            opportunity.OpportunityName = input.OpportunityName;
            opportunity.CustomerId = input.CustomerId;
            opportunity.LeadId = input.LeadId;
            opportunity.Amount = input.Amount;
            opportunity.Stage = input.Stage;
            opportunity.Probability = input.Probability;
            opportunity.ExpectedCloseDate = input.ExpectedCloseDate;
            opportunity.Status = input.Status;
            opportunity.AssignedTo = input.AssignedTo;
            opportunity.Source = input.Source;
            opportunity.Notes = input.Notes;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        input.CreatedDate = opportunity.CreatedDate;

        await LoadDropdowns(input);

        return View(input);
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int? id)
    {
        var opportunity = await _context.Opportunities
            .Include(x => x.Customer)
            .Include(x => x.Lead)
            .FirstOrDefaultAsync(x => x.OpportunityId == id);

        return opportunity == null
            ? NotFound()
            : View(opportunity);
    }

    [HttpPost, ActionName("Delete")]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var opportunity = await _context.Opportunities.FindAsync(id);

        if (opportunity == null)
            return NotFound();

        if (await _context.FollowUps.AnyAsync(x =>
            x.OpportunityId == id))
        {
            return BadRequest(
                "Cannot delete an opportunity with related follow-ups.");
        }

        _context.Opportunities.Remove(opportunity);
        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }
}
