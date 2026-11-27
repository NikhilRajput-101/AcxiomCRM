using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using AcxiomCRM.Data;
using AcxiomCRM.Models;
using AcxiomCRM.Services;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = "Admin,Manager,SalesExecutive")]
public class LeadsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly CrmAccessService _access;

    public LeadsController(
        ApplicationDbContext context,
        CrmAccessService access)
    {
        _context = context;
        _access = access;
    }

    private async Task<IQueryable<Lead>> AllowedLeads()
    {
        var query = _context.Leads.AsQueryable();

        if (!User.IsInRole("Admin"))
        {
            var ids = await _access.GetAllowedUserIdsAsync(User);

            query = query.Where(x =>
                x.AssignedTo != null &&
                ids.Contains(x.AssignedTo));
        }

        return query;
    }

    private async Task LoadUsers(string? selected = null)
    {
        var users = _context.Users.AsQueryable();

        if (!User.IsInRole("Admin"))
        {
            var ids = await _access.GetAllowedUserIdsAsync(User);
            users = users.Where(x => ids.Contains(x.Id));
        }

        ViewBag.AssignedTo = new SelectList(
            await users.ToListAsync(),
            "Id", "Email", selected);
    }

    public async Task<IActionResult> Index(
        string? search, string? status, string? assignedTo, string? priority)
    {
        var query = await AllowedLeads();

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(x =>
                x.LeadName.Contains(search) ||
                x.Email.Contains(search) ||
                x.Phone.Contains(search) ||
                (x.CompanyName != null && x.CompanyName.Contains(search)));
        }

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.Status == status);

        if (!string.IsNullOrWhiteSpace(assignedTo))
            query = query.Where(x => x.AssignedTo == assignedTo);
        if (!string.IsNullOrWhiteSpace(priority))
            query = query.Where(x => x.Priority == priority);
        await LoadUsers(assignedTo);
        var owners = (SelectList)ViewBag.AssignedTo;
        ViewBag.OwnerEmails = owners.ToDictionary(x => x.Value!, x => x.Text ?? x.Value!);

        return View(await query
            .OrderByDescending(x => x.CreatedDate)
            .ToListAsync());
    }

    public async Task<IActionResult> Details(int? id)
    {
        var query = await AllowedLeads();

        var lead = await query
            .FirstOrDefaultAsync(x => x.LeadId == id);

        if (lead == null) return NotFound();
        ViewBag.OwnerEmail = await _context.Users.Where(x => x.Id == lead.AssignedTo)
            .Select(x => x.Email).FirstOrDefaultAsync();
        return View(lead);
    }

    public async Task<IActionResult> Create()
    {
        await LoadUsers();

        return View(new Lead
        {
            AssignedTo = _access.GetUserId(User)
        });
    }

    private async Task ValidateAssignment(Lead lead)
    {
        if (string.IsNullOrWhiteSpace(lead.AssignedTo) ||
            !await _context.Users.AnyAsync(x =>
                x.Id == lead.AssignedTo) ||
            !await _access.CanAccessAsync(User, lead.AssignedTo))
        {
            ModelState.AddModelError(
                "AssignedTo", "Invalid user assignment.");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("LeadName,Email,Phone,CompanyName,Source,Status,ExpectedValue,AssignedTo,Priority,Notes")]
        Lead lead)
    {
        lead.LeadCode = Guid.NewGuid().ToString("N");
        lead.CreatedDate = DateTime.Now;
        lead.Status = "New";

        ModelState.Remove(nameof(Lead.Status));

        if (User.IsInRole("SalesExecutive") ||
            string.IsNullOrWhiteSpace(lead.AssignedTo))
        {
            lead.AssignedTo = _access.GetUserId(User);
        }

        await ValidateAssignment(lead);

        if (ModelState.IsValid)
        {
            _context.Leads.Add(lead);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        await LoadUsers(lead.AssignedTo);
        return View(lead);
    }

    public async Task<IActionResult> Edit(int? id)
    {
        var query = await AllowedLeads();

        var lead = await query
            .FirstOrDefaultAsync(x => x.LeadId == id);

        if (lead == null)
            return NotFound();

        await LoadUsers(lead.AssignedTo);

        return View(lead);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind("LeadId,LeadName,Email,Phone,CompanyName,Source,Status,ExpectedValue,AssignedTo,Priority,Notes")]
        Lead input)
    {
        if (id != input.LeadId)
            return NotFound();

        var query = await AllowedLeads();

        var lead = await query
            .FirstOrDefaultAsync(x => x.LeadId == id);

        if (lead == null)
            return NotFound();

        if (lead.Status == "Converted")
            return BadRequest("Converted leads cannot be edited.");

        if (!IsAllowedTransition(lead.Status, input.Status))
            ModelState.AddModelError("Status", "This status transition is not allowed.");

        if (input.Status == "Converted")
        {
            ModelState.AddModelError(
                "Status", "Use the lead conversion workflow.");
        }

        if (User.IsInRole("SalesExecutive"))
            input.AssignedTo = lead.AssignedTo;

        await ValidateAssignment(input);

        if (ModelState.IsValid)
        {
            lead.LeadName = input.LeadName;
            lead.Email = input.Email;
            lead.Phone = input.Phone;
            lead.CompanyName = input.CompanyName;
            lead.Source = input.Source;
            lead.Priority = input.Priority;
            lead.Notes = input.Notes;
            lead.Status = input.Status;
            lead.ExpectedValue = input.ExpectedValue;
            lead.AssignedTo = input.AssignedTo;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        input.LeadCode = lead.LeadCode;
        input.CreatedDate = lead.CreatedDate;

        await LoadUsers(input.AssignedTo);

        return View(input);
    }

    private static bool IsAllowedTransition(string current, string next)
    {
        if (current == next) return current != "Converted";
        return current switch
        {
            "New" => next is "Contacted" or "Qualified" or "Lost",
            "Contacted" => next is "Qualified" or "Lost",
            "Qualified" => next is "Contacted" or "Lost",
            "Lost" => next == "Contacted",
            _ => false
        };
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int? id)
    {
        var lead = await _context.Leads
            .FirstOrDefaultAsync(x => x.LeadId == id);

        return lead == null ? NotFound() : View(lead);
    }

    [HttpPost, ActionName("Delete")]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var lead = await _context.Leads.FindAsync(id);

        if (lead == null)
            return NotFound();

        if (lead.Status == "Converted" ||
            await _context.Opportunities.AnyAsync(x =>
                x.LeadId == id) ||
            await _context.FollowUps.AnyAsync(x =>
                x.LeadId == id) ||
            await _context.Activities.AnyAsync(x =>
                x.LeadId == id))
        {
            return BadRequest(
                "This lead cannot be deleted because it has related records or is converted.");
        }

        _context.Leads.Remove(lead);
        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }

[HttpPost]
[ValidateAntiForgeryToken]
public async Task<IActionResult> ConvertToCustomer(int id)
{
    await using var transaction =
        await _context.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable);

    try
    {
        var query = await AllowedLeads();

        var lead = await query.FirstOrDefaultAsync(
            x => x.LeadId == id);

        if (lead == null)
            return NotFound();

        if (lead.Status == "Converted")
        {
            TempData["Error"] =
                "This lead has already been converted.";

            return RedirectToAction(nameof(Index));
        }

        if (lead.Status != "Qualified")
        {
            TempData["Error"] =
                "Only qualified leads can be converted.";

            return RedirectToAction(nameof(Index));
        }

        if (string.IsNullOrWhiteSpace(lead.AssignedTo) ||
            !await _context.Users.AnyAsync(
                x => x.Id == lead.AssignedTo) ||
            !await _access.CanAccessAsync(User, lead.AssignedTo))
        {
            TempData["Error"] =
                "The lead does not have a valid user assignment.";

            return RedirectToAction(nameof(Index));
        }

        bool customerExists = await _context.Customers
            .AnyAsync(x =>
                x.Email == lead.Email ||
                x.Phone == lead.Phone);

        if (customerExists)
        {
            TempData["Error"] =
                "Conversion failed. A customer with this email or phone already exists.";

            return RedirectToAction(nameof(Index));
        }

        var customer = new Customer
        {
            CustomerCode = Guid.NewGuid().ToString("N"),
            CustomerName = lead.LeadName,
            Email = lead.Email,
            Phone = lead.Phone,
            CompanyName = lead.CompanyName,
            Status = "Active",
            CreatedDate = DateTime.Now,
            CreatedBy = _access.GetUserId(User),
            AssignedTo = lead.AssignedTo,
            Notes = "Converted from lead: " + lead.LeadCode +
                (string.IsNullOrWhiteSpace(lead.Notes) ? "" : "\n" + lead.Notes)
        };

        if (!TryValidateModel(customer))
        {
            TempData["Error"] =
                "Lead information does not meet customer validation requirements.";

            return RedirectToAction(nameof(Index));
        }

        _context.Customers.Add(customer);

        lead.Status = "Converted";

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        TempData["Success"] =
            "Lead successfully converted into a customer.";

        return RedirectToAction(nameof(Index));
    }
    catch (Exception ex) when (
        ex is DbUpdateException ||
        ex is System.Data.Common.DbException)
    {
        await transaction.RollbackAsync();

        TempData["Error"] =
            "Conversion could not be completed. Please try again.";

        return RedirectToAction(nameof(Index));
    }
}

}
