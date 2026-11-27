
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
[Route("api/opportunities")]
[Authorize(Roles = "Admin,Manager,SalesExecutive")]
public class OpportunitiesApiController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly CrmAccessService _access;
    private readonly UserManager<IdentityUser> _users;

    public OpportunitiesApiController(
        ApplicationDbContext context,
        CrmAccessService access,
        UserManager<IdentityUser> users)
    {
        _context = context;
        _access = access;
        _users = users;
    }

    private static OpportunityResponseDto Map(Opportunity x)
    {
        return new OpportunityResponseDto(
            x.OpportunityId,
            x.OpportunityName,
            x.CustomerId,
            x.LeadId,
            x.Amount,
            x.Stage,
            x.Probability,
            x.Status,
            x.ExpectedCloseDate,
            x.AssignedTo);
    }

    private async Task<IQueryable<Opportunity>> Allowed()
    {
        var query = _context.Opportunities
            .Include(x => x.Customer)
            .Include(x => x.Lead)
            .AsQueryable();

        if (User.IsInRole("Admin"))
            return query;

        var ids = await _access
            .GetAllowedUserIdsAsync(User);

        return query.Where(x =>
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

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var query = await Allowed();

        var opportunities = await query
            .AsNoTracking()
            .OrderByDescending(x => x.OpportunityId)
            .ToListAsync();

        return Ok(opportunities.Select(Map));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var query = await Allowed();

        var opportunity = await query
            .FirstOrDefaultAsync(x => x.OpportunityId == id);

        if (opportunity == null)
            return NotFound();

        return Ok(Map(opportunity));
    }

    [HttpPost]
    public async Task<IActionResult> Create(OpportunityDto dto)
    {
        var customer = await _context.Customers
            .FindAsync(dto.CustomerId);

        if (customer == null)
            return BadRequest("Invalid customer.");

        if (!await _access.CanAccessAsync(
            User, customer.AssignedTo))
        {
            return Forbid();
        }

        var assignedTo = User.IsInRole("SalesExecutive")
            ? _access.GetUserId(User)
            : dto.AssignedTo ?? _access.GetUserId(User);

        if (await _users.FindByIdAsync(assignedTo) == null)
            return BadRequest("Invalid assigned user.");

        if (!await _access.CanAccessAsync(User, assignedTo))
            return Forbid();

        if (customer.AssignedTo != assignedTo)
            return BadRequest("Customer and opportunity owners must match.");

        if (dto.LeadId.HasValue)
        {
            var lead = await _context.Leads
                .FindAsync(dto.LeadId.Value);

            if (lead == null)
                return BadRequest("Invalid lead.");

            if (!await _access.CanAccessAsync(
                User, lead.AssignedTo))
            {
                return Forbid();
            }

            if (lead.AssignedTo != assignedTo)
                return BadRequest("Lead and opportunity owners must match.");
        }

        string status = dto.Stage switch
        {
            "Won" => "Won",
            "Lost" => "Lost",
            _ => "Open"
        };

        if (dto.ExpectedCloseDate == default)
            return BadRequest("Expected close date is required.");

        if (status == "Open" &&
            dto.ExpectedCloseDate.Date < DateTime.Today)
        {
            return BadRequest(
                "Expected close date cannot be in the past.");
        }

        var opportunity = new Opportunity
        {
            OpportunityName = dto.OpportunityName,
            CustomerId = dto.CustomerId,
            LeadId = dto.LeadId,
            Amount = dto.Amount,
            Stage = dto.Stage,

            Probability = dto.Stage == "Won"
                ? 100
                : dto.Stage == "Lost"
                    ? 0
                    : dto.Probability,

            Status = status,
            ExpectedCloseDate = dto.ExpectedCloseDate,
            AssignedTo = assignedTo,
            Source = dto.Source,
            Notes = dto.Notes,
            CreatedDate = DateTime.Now
        };

        _context.Opportunities.Add(opportunity);

        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetById),
            new { id = opportunity.OpportunityId },
            Map(opportunity));
    }
}
