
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
            x.CreatedDate);
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var query = await AllowedCustomers();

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
        var assignedTo = User.IsInRole("SalesExecutive")
            ? _access.GetUserId(User)
            : dto.AssignedTo ?? _access.GetUserId(User);

        if (await _users.FindByIdAsync(assignedTo) == null)
            return BadRequest("Invalid assigned user.");

        if (!await _access.CanAccessAsync(User, assignedTo))
            return Forbid();

        if (await _context.Customers.AnyAsync(x =>
            x.Email == dto.Email || x.Phone == dto.Phone))
        {
            return Conflict("Email or phone already exists.");
        }

        var customer = new Customer
        {
            CustomerCode = Guid.NewGuid().ToString("N"),
            CustomerName = dto.CustomerName,
            Email = dto.Email,
            Phone = dto.Phone,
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
                x.Email == dto.Email || x.Phone == dto.Phone))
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
        int id, CustomerDto dto)
    {
        var query = await AllowedCustomers();

        var customer = await query
            .FirstOrDefaultAsync(x => x.CustomerId == id);

        if (customer == null)
            return NotFound();

        var assignedTo = User.IsInRole("SalesExecutive")
            ? customer.AssignedTo
            : dto.AssignedTo ?? customer.AssignedTo;

        if (string.IsNullOrWhiteSpace(assignedTo) ||
            await _users.FindByIdAsync(assignedTo) == null)
        {
            return BadRequest("Invalid assigned user.");
        }

        if (!await _access.CanAccessAsync(User, assignedTo))
            return Forbid();

        if (await _context.Customers.AnyAsync(x =>
            x.CustomerId != id &&
            (x.Email == dto.Email || x.Phone == dto.Phone)))
        {
            return Conflict("Email or phone already exists.");
        }

        customer.CustomerName = dto.CustomerName;
        customer.Email = dto.Email;
        customer.Phone = dto.Phone;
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
                (x.Email == dto.Email || x.Phone == dto.Phone)))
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

        customer.Status = "Inactive";

        await _context.SaveChangesAsync();

        return NoContent();
    }
}
