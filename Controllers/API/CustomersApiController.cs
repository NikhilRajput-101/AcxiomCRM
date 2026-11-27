using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using AcxiomCRM.Data;
using AcxiomCRM.Models;
using AcxiomCRM.DTOs;
using AcxiomCRM.Services;

namespace AcxiomCRM.Controllers.Api;

[ApiController]
[Route("api/customers")]
[Authorize(Roles = "Admin,Manager,SalesExecutive")]
public class CustomersApiController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly CrmAccessService _access;
    private readonly UserManager<IdentityUser> _users;

    public CustomersApiController(
        ApplicationDbContext context,
        CrmAccessService access,
        UserManager<IdentityUser> users)
    {
        _context = context;
        _access = access;
        _users = users;
    }

    private async Task<IQueryable<Customer>> AllowedCustomers()
    {
        var query = _context.Customers.AsQueryable();

        if (User.IsInRole("Admin"))
            return query;

        var ids = await _access.GetAllowedUserIdsAsync(User);

        return query.Where(x =>
            x.AssignedTo != null &&
            ids.Contains(x.AssignedTo));
    }

    private static CustomerResponseDto Map(Customer x)
    {
        return new CustomerResponseDto(
            x.CustomerId,
            x.CustomerCode,
            x.CustomerName,
            x.Email,
            x.Phone,
            x.CompanyName,
            x.Status,
            x.AssignedTo,
            x.CreatedDate,
            x.Address,
            x.City,
            x.State,
            x.Notes);
    }

    private async Task<bool> HasRelatedRecords(int id)
    {
        return await _context.Opportunities
                   .AnyAsync(x => x.CustomerId == id)

               || await _context.FollowUps
                   .AnyAsync(x => x.CustomerId == id)

               || await _context.Activities
                   .AnyAsync(x => x.CustomerId == id);
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        string? search,
        string? status)
    {
        var query = await AllowedCustomers();

        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();

            query = query.Where(x =>
                x.CustomerName.Contains(search) ||
                x.Email.Contains(search) ||
                x.Phone.Contains(search) ||
                (x.CompanyName != null &&
                 x.CompanyName.Contains(search)));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!new[] { "Active", "Inactive" }.Contains(status))
                return BadRequest("Invalid customer status.");

            query = query.Where(x => x.Status == status);
        }

        var customers = await query
            .AsNoTracking()
            .OrderByDescending(x => x.CustomerId)
            .ToListAsync();

        return Ok(customers.Select(Map));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var query = await AllowedCustomers();

        var customer = await query
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.CustomerId == id);

        if (customer == null)
            return NotFound();

        return Ok(Map(customer));
    }

    [HttpPost]
    public async Task<IActionResult> Create(CustomerDto dto)
    {
        var assignedTo =
            User.IsInRole("SalesExecutive") ||
            string.IsNullOrWhiteSpace(dto.AssignedTo)

                ? _access.GetUserId(User)
                : dto.AssignedTo;

        if (await _users.FindByIdAsync(assignedTo) == null)
            return BadRequest("Invalid assigned user.");

        if (!await _access.CanAccessAsync(User, assignedTo))
            return Forbid();

        if (dto.Status == "Inactive" &&
            !User.IsInRole("Admin"))
        {
            return Forbid();
        }

        var email = dto.Email.Trim();
        var phone = dto.Phone.Trim();

        if (await _context.Customers.AnyAsync(x =>
            x.Email == email || x.Phone == phone))
        {
            return Conflict("Email or phone already exists.");
        }

        var customer = new Customer
        {
            CustomerCode = Guid.NewGuid().ToString("N"),
            CustomerName = dto.CustomerName.Trim(),
            Email = email,
            Phone = phone,
            CompanyName = dto.CompanyName,
            Address = dto.Address,
            City = dto.City,
            State = dto.State,
            Notes = dto.Notes,
            Status = dto.Status,
            AssignedTo = assignedTo,
            CreatedBy = _access.GetUserId(User),
            CreatedDate = DateTime.Now
        };

        _context.Customers.Add(customer);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            if (await _context.Customers.AnyAsync(x =>
                x.Email == email || x.Phone == phone))
            {
                return Conflict("Duplicate customer.");
            }

            throw;
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = customer.CustomerId },
            Map(customer));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id,
        CustomerDto dto)
    {
        var query = await AllowedCustomers();

        var customer = await query
            .FirstOrDefaultAsync(x => x.CustomerId == id);

        if (customer == null)
            return NotFound();

        var assignedTo = User.IsInRole("SalesExecutive")
            ? customer.AssignedTo
            : string.IsNullOrWhiteSpace(dto.AssignedTo)
                ? customer.AssignedTo
                : dto.AssignedTo;

        if (string.IsNullOrWhiteSpace(assignedTo) ||
            await _users.FindByIdAsync(assignedTo) == null)
        {
            return BadRequest("Invalid assigned user.");
        }

        if (!await _access.CanAccessAsync(User, assignedTo))
            return Forbid();

        if (customer.Status != dto.Status &&
            !User.IsInRole("Admin"))
        {
            return Forbid();
        }

        if (customer.Status != "Inactive" &&
            dto.Status == "Inactive" &&
            await HasRelatedRecords(id))
        {
            return Conflict(
                "Customer cannot be deactivated because related records exist.");
        }

        if (customer.AssignedTo != assignedTo &&
            await HasRelatedRecords(id))
        {
            return Conflict(
                "Customer ownership cannot be changed while related records exist.");
        }

        var email = dto.Email.Trim();
        var phone = dto.Phone.Trim();

        if (await _context.Customers.AnyAsync(x =>
            x.CustomerId != id &&
            (x.Email == email || x.Phone == phone)))
        {
            return Conflict("Email or phone already exists.");
        }

        customer.CustomerName = dto.CustomerName.Trim();
        customer.Email = email;
        customer.Phone = phone;
        customer.CompanyName = dto.CompanyName;
        customer.Address = dto.Address;
        customer.City = dto.City;
        customer.State = dto.State;
        customer.Notes = dto.Notes;
        customer.Status = dto.Status;
        customer.AssignedTo = assignedTo;

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            if (await _context.Customers.AnyAsync(x =>
                x.CustomerId != id &&
                (x.Email == email || x.Phone == phone)))
            {
                return Conflict("Duplicate customer.");
            }

            throw;
        }

        return Ok(Map(customer));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        var customer = await _context.Customers.FindAsync(id);

        if (customer == null)
            return NotFound();

        if (customer.Status == "Inactive")
            return NoContent();

        if (await HasRelatedRecords(id))
        {
            return Conflict(
                "Customer cannot be deactivated because related records exist.");
        }

        customer.Status = "Inactive";

        await _context.SaveChangesAsync();

        return NoContent();
    }
}