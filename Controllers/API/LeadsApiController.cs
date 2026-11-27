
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
[Route("api/leads")]
[Authorize(Roles = "Admin,Manager,SalesExecutive")]
public class LeadsApiController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly CrmAccessService _access;
    private readonly UserManager<IdentityUser> _users;

    public LeadsApiController(
        ApplicationDbContext context,
        CrmAccessService access,
        UserManager<IdentityUser> users)
    {
        _context = context;
        _access = access;
        _users = users;
    }

    private static LeadResponseDto Map(Lead x)
    {
        return new LeadResponseDto(
            x.LeadId,
            x.LeadCode,
            x.LeadName,
            x.Email,
            x.Phone,
            x.Source,
            x.Status,
            x.ExpectedValue,
            x.AssignedTo);
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var query = _context.Leads.AsQueryable();

        if (!User.IsInRole("Admin"))
        {
            var ids = await _access
                .GetAllowedUserIdsAsync(User);

            query = query.Where(x =>
                x.AssignedTo != null &&
                ids.Contains(x.AssignedTo));
        }

        var leads = await query
            .AsNoTracking()
            .OrderByDescending(x => x.LeadId)
            .ToListAsync();

        return Ok(leads.Select(Map));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var lead = await _context.Leads.FindAsync(id);

        if (lead == null ||
            !await _access.CanAccessAsync(User, lead.AssignedTo))
        {
            return NotFound();
        }

        return Ok(Map(lead));
    }

    [HttpPost]
    public async Task<IActionResult> Create(LeadDto dto)
    {
        var assignedTo = User.IsInRole("SalesExecutive")
            ? _access.GetUserId(User)
            : dto.AssignedTo ?? _access.GetUserId(User);

        if (await _users.FindByIdAsync(assignedTo) == null)
            return BadRequest("Invalid assigned user.");

        if (!await _access.CanAccessAsync(User, assignedTo))
            return Forbid();

        var lead = new Lead
        {
            LeadCode = Guid.NewGuid().ToString("N"),
            LeadName = dto.LeadName,
            Email = dto.Email,
            Phone = dto.Phone,
            CompanyName = dto.CompanyName,
            Source = dto.Source,
            Status = "New",
            ExpectedValue = dto.ExpectedValue,
            AssignedTo = assignedTo,
            CreatedDate = DateTime.Now
        };

        _context.Leads.Add(lead);

        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetById),
            new { id = lead.LeadId },
            Map(lead));
    }
}
