using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AcxiomCRM.Data;
using AcxiomCRM.Models;
using AcxiomCRM.Services;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = "Admin,Manager,SalesExecutive")]
public class HomeController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly CrmAccessService _access;

    public HomeController(
        ApplicationDbContext context,
        CrmAccessService access)
    {
        _context = context;
        _access = access;
    }

    public async Task<IActionResult> Index(string period = "all", DateTime? fromDate = null, DateTime? toDate = null)
    {
        var customers = _context.Customers.AsQueryable();
        var leads = _context.Leads.AsQueryable();
        var opportunities = _context.Opportunities.AsQueryable();
        var followUps = _context.FollowUps.AsQueryable();
        var activities = _context.Activities.AsQueryable();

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

            followUps = followUps.Where(x =>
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

            activities = activities.Where(x =>
                x.AssignedTo != null &&
                ids.Contains(x.AssignedTo) &&

                (x.CustomerId == null ||
                    (x.Customer != null &&
                     x.Customer.AssignedTo != null &&
                     ids.Contains(x.Customer.AssignedTo))) &&

                (x.LeadId == null ||
                    (x.Lead != null &&
                     x.Lead.AssignedTo != null &&
                     ids.Contains(x.Lead.AssignedTo))));
        }

        // Date filters (server-local calendar dates).
        var today = DateTime.Today;
        DateTime? start = null;
        DateTime? end = null;
        period = (period ?? "all").ToLowerInvariant();
        if (!ModelState.IsValid)
            return BadRequest("Invalid date filter.");

        switch (period)
        {
            case "today":
                start = today;
                end = today.AddDays(1);
                break;
            case "week":
                start = today.AddDays(-((int)today.DayOfWeek + 6) % 7);
                end = start.Value.AddDays(7);
                break;
            case "month":
                start = new DateTime(today.Year, today.Month, 1);
                end = start.Value.AddMonths(1);
                break;
            case "custom":
                if (!fromDate.HasValue || !toDate.HasValue ||
                    fromDate.Value.Date > toDate.Value.Date ||
                    fromDate.Value.Year < 1000 || toDate.Value.Year >= 9999 ||
                    (toDate.Value.Date - fromDate.Value.Date).TotalDays > 3660)
                {
                    ViewBag.FilterError = "Choose a valid date range of at most 3661 days.";
                    period = "all";
                    break;
                }
                start = fromDate.Value.Date;
                end = toDate.Value.Date.AddDays(1);
                break;
            default:
                period = "all";
                break;
        }

        ViewBag.Period = period;
        ViewBag.FromDate = start?.ToString("yyyy-MM-dd");
        ViewBag.ToDate = end?.AddDays(-1).ToString("yyyy-MM-dd");

        // Sales chart uses expected close dates, independently of creation dates.
        var salesOpportunities = opportunities;
        if (start.HasValue && end.HasValue)
        {
            var first = start.Value;
            var last = end.Value;
            customers = customers.Where(x => x.CreatedDate >= first && x.CreatedDate < last);
            leads = leads.Where(x => x.CreatedDate >= first && x.CreatedDate < last);
            opportunities = opportunities.Where(x => x.CreatedDate >= first && x.CreatedDate < last);
            followUps = followUps.Where(x => x.FollowUpDate >= first && x.FollowUpDate < last);
            activities = activities.Where(x => x.ActivityDate >= first && x.ActivityDate < last);
            salesOpportunities = salesOpportunities.Where(x =>
                x.ExpectedCloseDate >= first && x.ExpectedCloseDate < last);
        }

        // Dashboard role

        ViewBag.Role = User.IsInRole("Admin")
            ? "Administrator"
            : User.IsInRole("Manager")
                ? "Manager"
                : "Sales Executive";

        // Customer and lead metrics

        ViewBag.Customers = await customers.CountAsync();

        ViewBag.Leads = await leads.CountAsync();

        ViewBag.OpenLeads = await leads.CountAsync(x =>
            x.Status == "New" ||
            x.Status == "Contacted" ||
            x.Status == "Qualified");

        // Opportunity metrics

        ViewBag.Opportunities = await opportunities.CountAsync();

        ViewBag.OpenDeals = await opportunities
            .CountAsync(x => x.Status == "Open");

        ViewBag.WonDeals = await opportunities
            .CountAsync(x => x.Status == "Won");

        ViewBag.LostDeals = await opportunities
            .CountAsync(x => x.Status == "Lost");

        ViewBag.Pipeline = await opportunities
            .Where(x => x.Status == "Open")
            .SumAsync(x => (decimal?)x.Amount) ?? 0m;

        ViewBag.Revenue = await opportunities
            .Where(x => x.Status == "Won")
            .SumAsync(x => (decimal?)x.Amount) ?? 0m;

        // Follow-up and activity metrics

        ViewBag.FollowUps = await followUps.CountAsync();

        ViewBag.Activities = await activities.CountAsync();

        ViewBag.PendingFollowUps = await followUps
            .CountAsync(x => x.Status == "Planned");

        // Lead status chart

        var leadStatuses = new[]
        {
            "New",
            "Contacted",
            "Qualified",
            "Lost",
            "Converted"
        };

        var leadCounts = await leads
            .GroupBy(x => x.Status)
            .Select(g => new
            {
                Status = g.Key,
                Count = g.Count()
            })
            .ToDictionaryAsync(x => x.Status, x => x.Count);

        ViewBag.LeadLabels = leadStatuses;

        ViewBag.LeadData = leadStatuses
            .Select(s => leadCounts.GetValueOrDefault(s, 0))
            .ToArray();

        // Opportunity stage chart

        var stages = new[]
        {
            "Qualification",
            "Proposal",
            "Negotiation",
            "Won",
            "Lost"
        };

        var stageCounts = await opportunities
            .GroupBy(x => x.Stage)
            .Select(g => new
            {
                Stage = g.Key,
                Count = g.Count()
            })
            .ToDictionaryAsync(x => x.Stage, x => x.Count);

        ViewBag.StageLabels = stages;

        ViewBag.StageData = stages
            .Select(s => stageCounts.GetValueOrDefault(s, 0))
            .ToArray();

        // Monthly won opportunity value
        // Last 12 months using expected close date

        var currentMonth = new DateTime(
            DateTime.Today.Year,
            DateTime.Today.Month,
            1);

        var startMonth = start.HasValue
            ? new DateTime(start.Value.Year, start.Value.Month, 1)
            : currentMonth.AddMonths(-11);
        var lastDay = end?.AddDays(-1);
        var endMonth = lastDay.HasValue
            ? new DateTime(lastDay.Value.Year, lastDay.Value.Month, 1).AddMonths(1)
            : currentMonth.AddMonths(1);

        var monthlySales = await salesOpportunities
            .Where(x =>
                x.Status == "Won" &&
                x.ExpectedCloseDate >= startMonth &&
                x.ExpectedCloseDate < endMonth)
            .GroupBy(x => new
            {
                x.ExpectedCloseDate.Year,
                x.ExpectedCloseDate.Month
            })
            .Select(g => new
            {
                g.Key.Year,
                g.Key.Month,
                Total = g.Sum(x => x.Amount)
            })
            .ToListAsync();

        var monthLabels = new List<string>();
        var monthValues = new List<decimal>();

        for (var month = startMonth; month < endMonth; month = month.AddMonths(1))
        {
            monthLabels.Add(month.ToString("MMM yy"));

            var sales = monthlySales.FirstOrDefault(x =>
                x.Year == month.Year &&
                x.Month == month.Month);

            monthValues.Add(sales?.Total ?? 0m);
        }

        ViewBag.MonthLabels = monthLabels;
        ViewBag.MonthData = monthValues;

        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [AllowAnonymous]
    [ResponseCache(
        Duration = 0,
        Location = ResponseCacheLocation.None,
        NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel
        {
            RequestId = System.Diagnostics.Activity.Current?.Id
                ?? HttpContext.TraceIdentifier
        });
    }
}
