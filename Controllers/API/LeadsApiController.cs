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

    private async Task<IQueryable<Lead>> AllowedLeads()
    {
        var query = _context.Leads.AsQueryable();

        if (User.IsInRole("Admin"))
            return query;

        var ids = await _access
            .GetAllowedUserIdsAsync(User);

        return query.Where(x =>
            x.AssignedTo != null &&
            ids.Contains(x.AssignedTo));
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
            x.AssignedTo,
            x.CompanyName,
            x.Priority,
            x.Notes,
            x.CreatedDate);
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        string? search,
        string? status,
        string? priority,
        string? assignedTo)
    {
        var query = await AllowedLeads();

        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();

            query = query.Where(x =>
                x.LeadName.Contains(search) ||
                x.Email.Contains(search) ||
                x.Phone.Contains(search) ||
                (x.CompanyName != null &&
                 x.CompanyName.Contains(search)));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!new[]
            {
                "New",
                "Contacted",
                "Qualified",
                "Lost",
                "Converted"
            }.Contains(status))
            {
                return BadRequest("Invalid lead status.");
            }

            query = query.Where(x =>
                x.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(priority))
        {
            if (!new[]
            {
                "Low",
                "Medium",
                "High"
            }.Contains(priority))
            {
                return BadRequest("Invalid lead priority.");
            }

            query = query.Where(x =>
                x.Priority == priority);
        }

        if (!string.IsNullOrWhiteSpace(assignedTo))
        {
            query = query.Where(x =>
                x.AssignedTo == assignedTo);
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
        var query = await AllowedLeads();

        var lead = await query
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.LeadId == id);

        if (lead == null)
            return NotFound();

        return Ok(Map(lead));
    }

    [HttpPost]
    public async Task<IActionResult> Create(LeadDto dto)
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

        var lead = new Lead
        {
            LeadCode = Guid.NewGuid().ToString("N"),

            LeadName = dto.LeadName.Trim(),

            Email = dto.Email.Trim(),

            Phone = dto.Phone.Trim(),

            CompanyName = dto.CompanyName,

            Source = dto.Source,

            Status = "New",

            Priority = dto.Priority,

            Notes = dto.Notes,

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