using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc; 
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using AcxiomCRM.Data;
using AcxiomCRM.Models;
using AcxiomCRM.Services;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = "Admin,Manager,SalesExecutive")]
public class CustomersController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly CrmAccessService _access;

    public CustomersController(
        ApplicationDbContext context,
        CrmAccessService access)
    {
        _context = context;
        _access = access;
    }

    private async Task<IQueryable<Customer>> AllowedCustomers()
    {
        var query = _context.Customers.AsQueryable();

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
        string? search, string? status)
    {
        var query = await AllowedCustomers();
        search = search?.Trim();
        ViewBag.Search = search;
        ViewBag.Status = status;

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(x =>
                x.CustomerName.Contains(search) ||
                x.Email.Contains(search) ||
                x.Phone.Contains(search) ||
                (x.CompanyName != null && x.CompanyName.Contains(search)));
        }

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.Status == status);

        return View(await query
            .OrderByDescending(x => x.CreatedDate)
            .ToListAsync());
    }

    public async Task<IActionResult> Details(int? id)
    {
        var query = await AllowedCustomers();

        var customer = await query
            .FirstOrDefaultAsync(x => x.CustomerId == id);

        if (customer == null)
            return NotFound();

        var opportunities = _context.Opportunities.AsNoTracking()
            .Where(x => x.CustomerId == customer.CustomerId);
        var followUps = _context.FollowUps.AsNoTracking()
            .Where(x => x.CustomerId == customer.CustomerId ||
                (x.Opportunity != null && x.Opportunity.CustomerId == customer.CustomerId));
        var activities = _context.Activities.AsNoTracking()
            .Where(x => x.CustomerId == customer.CustomerId);

        if (!User.IsInRole("Admin"))
        {
            var ids = await _access.GetAllowedUserIdsAsync(User);
            opportunities = opportunities.Where(x => x.AssignedTo != null && ids.Contains(x.AssignedTo) &&
                (x.LeadId == null || (x.Lead != null && x.Lead.AssignedTo != null && ids.Contains(x.Lead.AssignedTo))));
            followUps = followUps.Where(x => x.AssignedTo != null && ids.Contains(x.AssignedTo) &&
                (x.CustomerId == null || (x.Customer != null && x.Customer.AssignedTo != null && ids.Contains(x.Customer.AssignedTo))) &&
                (x.LeadId == null || (x.Lead != null && x.Lead.AssignedTo != null && ids.Contains(x.Lead.AssignedTo))) &&
                (x.OpportunityId == null || (x.Opportunity != null && x.Opportunity.AssignedTo != null && ids.Contains(x.Opportunity.AssignedTo) &&
                    x.Opportunity.Customer != null && x.Opportunity.Customer.AssignedTo != null && ids.Contains(x.Opportunity.Customer.AssignedTo) &&
                    (x.Opportunity.LeadId == null || (x.Opportunity.Lead != null && x.Opportunity.Lead.AssignedTo != null && ids.Contains(x.Opportunity.Lead.AssignedTo))))));
            activities = activities.Where(x => x.AssignedTo != null && ids.Contains(x.AssignedTo) &&
                (x.LeadId == null || (x.Lead != null && x.Lead.AssignedTo != null && ids.Contains(x.Lead.AssignedTo))));
        }

        ViewBag.Opportunities = await opportunities.OrderByDescending(x => x.CreatedDate).ToListAsync();
        ViewBag.FollowUps = await followUps.OrderByDescending(x => x.FollowUpDate).ToListAsync();
        ViewBag.Activities = await activities.OrderByDescending(x => x.ActivityDate).ToListAsync();
        return View(customer);
    }

    public async Task<IActionResult> Create()
    {
        await LoadUsers();

        return View(new Customer
        {
            AssignedTo = _access.GetUserId(User)
        });
    }

    private async Task ValidateCustomer(
        Customer customer, int excludeId = 0)
    {
        if (await _context.Customers.AnyAsync(x =>
            x.Email == customer.Email &&
            x.CustomerId != excludeId))
        {
            ModelState.AddModelError(
                "Email", "Email already exists.");
        }

        if (await _context.Customers.AnyAsync(x =>
            x.Phone == customer.Phone &&
            x.CustomerId != excludeId))
        {
            ModelState.AddModelError(
                "Phone", "Phone already exists.");
        }

        if (string.IsNullOrWhiteSpace(customer.AssignedTo) ||
            !await _context.Users.AnyAsync(x =>
                x.Id == customer.AssignedTo) ||
            !await _access.CanAccessAsync(
                User, customer.AssignedTo))
        {
            ModelState.AddModelError(
                "AssignedTo", "Invalid user assignment.");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("CustomerName,Email,Phone,CompanyName,Address,City,State,Status,AssignedTo,Notes")]
        Customer customer)
    {
        customer.CustomerCode = Guid.NewGuid().ToString("N");
        customer.CreatedDate = DateTime.Now;
        customer.CreatedBy = _access.GetUserId(User);

        if (User.IsInRole("SalesExecutive") ||
            string.IsNullOrWhiteSpace(customer.AssignedTo))
        {
            customer.AssignedTo = _access.GetUserId(User);
        }

        await ValidateCustomer(customer);

        if (ModelState.IsValid)
        {
            _context.Customers.Add(customer);

            try
            {
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(
                    "", "Unable to save customer.");
            }
        }

        await LoadUsers(customer.AssignedTo);
        return View(customer);
    }

    public async Task<IActionResult> Edit(int? id)
    {
        var query = await AllowedCustomers();

        var customer = await query
            .FirstOrDefaultAsync(x => x.CustomerId == id);

        if (customer == null)
            return NotFound();

        await LoadUsers(customer.AssignedTo);
        return View(customer);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind("CustomerId,CustomerName,Email,Phone,CompanyName,Address,City,State,Status,AssignedTo,Notes")]
        Customer input)
    {
        if (id != input.CustomerId)
            return NotFound();

        var query = await AllowedCustomers();

        var customer = await query
            .FirstOrDefaultAsync(x => x.CustomerId == id);

        if (customer == null)
            return NotFound();

        if (User.IsInRole("SalesExecutive"))
            input.AssignedTo = customer.AssignedTo;

        await ValidateCustomer(input, id);

        if (ModelState.IsValid)
        {
            customer.CustomerName = input.CustomerName;
            customer.Email = input.Email;
            customer.Phone = input.Phone;
            customer.CompanyName = input.CompanyName;
            customer.Address = input.Address;
            customer.City = input.City;
            customer.State = input.State;
            customer.Status = input.Status;
            customer.AssignedTo = input.AssignedTo;
            customer.Notes = input.Notes;

            try
            {
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(
                    "", "Unable to update customer.");
            }
        }

        input.CustomerCode = customer.CustomerCode;
        input.CreatedDate = customer.CreatedDate;
        input.CreatedBy = customer.CreatedBy;

        await LoadUsers(input.AssignedTo);
        return View(input);
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int? id)
    {
        var customer = await _context.Customers
            .FirstOrDefaultAsync(x => x.CustomerId == id);

        return customer == null
            ? NotFound()
            : View(customer);
    }

    [HttpPost, ActionName("Delete")]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var customer = await _context.Customers.FindAsync(id);

        if (customer == null)
            return NotFound();

        // Protect related CRM records.
        if (await _context.Opportunities.AnyAsync(x =>
                x.CustomerId == id) ||
            await _context.FollowUps.AnyAsync(x =>
                x.CustomerId == id) ||
            await _context.Activities.AnyAsync(x =>
                x.CustomerId == id))
        {
            ModelState.AddModelError(
                "", "Customer has related CRM records.");

            return View("Delete", customer);
        }

        customer.Status = "Inactive";
        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }
}
