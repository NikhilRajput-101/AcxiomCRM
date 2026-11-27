
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AcxiomCRM.Data;
using AcxiomCRM.Models;
using AcxiomCRM.Services;
using System.Text;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = "Admin,Manager,SalesExecutive")]
public class ReportsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly CrmAccessService _access;

    public ReportsController(
        ApplicationDbContext context,
        CrmAccessService access)
    {
        _context = context;
        _access = access;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string reportType = "Customers",
        string? search = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        string sort = "asc",
        int page = 1,
        bool export = false)
    {
        if (reportType == "Audit" &&
            !User.IsInRole("Admin"))
        {
            return Forbid();
        }

        if (reportType == "UserActivity" &&
            !User.IsInRole("Admin") &&
            !User.IsInRole("Manager"))
        {
            return Forbid();
        }

        if (fromDate.HasValue && toDate.HasValue &&
            fromDate.Value.Date > toDate.Value.Date)
        {
            return BadRequest("Invalid date range.");
        }

        var model = new ReportViewModel
        {
            ReportType = reportType,
            Search = search,
            FromDate = fromDate,
            ToDate = toDate,
            Sort = sort
        };

        bool isAdmin = User.IsInRole("Admin");

        var ids = await _access
            .GetAllowedUserIdsAsync(User);

        var users = await _context.Users
            .Where(x => isAdmin || ids.Contains(x.Id))
            .ToDictionaryAsync(
                x => x.Id,
                x => x.Email ?? x.Id);

        string Owner(string? id)
        {
            if (id == null)
                return "Unassigned";

            return users.TryGetValue(id, out var email)
                ? email
                : "Unknown";
        }

        bool InDateRange(DateTime date)
        {
            return (!fromDate.HasValue ||
                    date.Date >= fromDate.Value.Date)
                && (!toDate.HasValue ||
                    date.Date <= toDate.Value.Date);
        }

        var customers = _context.Customers
            .AsNoTracking();

        var leads = _context.Leads
            .AsNoTracking();

        var opportunities = _context.Opportunities
            .AsNoTracking();

        var followUps = _context.FollowUps
            .AsNoTracking();

        var activities = _context.Activities
            .AsNoTracking();

        if (!isAdmin)
        {
            customers = customers.Where(x =>
                x.AssignedTo != null &&
                ids.Contains(x.AssignedTo));

            leads = leads.Where(x =>
                x.AssignedTo != null &&
                ids.Contains(x.AssignedTo));

            opportunities = opportunities.Where(x =>
                x.AssignedTo != null &&
                ids.Contains(x.AssignedTo) &&
                customers.Any(c =>
                    c.CustomerId == x.CustomerId) &&
                (x.LeadId == null ||
                 leads.Any(l => l.LeadId == x.LeadId)));

            followUps = followUps.Where(x =>
                x.AssignedTo != null &&
                ids.Contains(x.AssignedTo) &&
                (x.CustomerId == null ||
                 customers.Any(c =>
                     c.CustomerId == x.CustomerId)) &&
                (x.LeadId == null ||
                 leads.Any(l => l.LeadId == x.LeadId)) &&
                (x.OpportunityId == null ||
                 opportunities.Any(o =>
                     o.OpportunityId == x.OpportunityId)));

            activities = activities.Where(x =>
                x.AssignedTo != null &&
                ids.Contains(x.AssignedTo) &&
                (x.CustomerId == null ||
                 customers.Any(c =>
                     c.CustomerId == x.CustomerId)) &&
                (x.LeadId == null ||
                 leads.Any(l => l.LeadId == x.LeadId)));
        }

        switch (reportType)
        {
            case "Customers":
            {
                model.Columns = new()
                {
                    "Customer", "Email", "Phone",
                    "Company", "Status", "Owner",
                    "Created Date"
                };

                var data = (await customers.ToListAsync())
                    .Where(x => InDateRange(x.CreatedDate))
                    .ToList();

                model.Rows = data.Select(x => new[]
                {
                    x.CustomerName,
                    x.Email,
                    x.Phone,
                    x.CompanyName ?? "",
                    x.Status,
                    Owner(x.AssignedTo),
                    x.CreatedDate.ToString("yyyy-MM-dd")
                }).ToList();

                model.Summary["Total Customers"] =
                    data.Count.ToString();

                model.Summary["Active Customers"] =
                    data.Count(x => x.Status == "Active")
                        .ToString();

                break;
            }

            case "Leads":
            {
                model.Columns = new()
                {
                    "Lead", "Source", "Status",
                    "Expected Value", "Owner",
                    "Created Date", "Converted"
                };

                var data = (await leads.ToListAsync())
                    .Where(x => InDateRange(x.CreatedDate))
                    .ToList();

                model.Rows = data.Select(x => new[]
                {
                    x.LeadName,
                    x.Source ?? "",
                    x.Status,
                    x.ExpectedValue.ToString("F2"),
                    Owner(x.AssignedTo),
                    x.CreatedDate.ToString("yyyy-MM-dd"),
                    x.Status == "Converted" ? "Yes" : "No"
                }).ToList();

                model.Summary["Total Leads"] =
                    data.Count.ToString();

                model.Summary["Converted Leads"] =
                    data.Count(x => x.Status == "Converted")
                        .ToString();

                break;
            }

            case "FollowUps":
            {
                model.Columns = new()
                {
                    "Subject", "Type", "Date",
                    "Status", "Owner", "Overdue"
                };

                var data = (await followUps.ToListAsync())
                    .Where(x => InDateRange(x.FollowUpDate))
                    .ToList();

                model.Rows = data.Select(x => new[]
                {
                    x.Subject,
                    x.FollowUpType,
                    x.FollowUpDate.ToString("yyyy-MM-dd"),
                    x.Status,
                    Owner(x.AssignedTo),
                    x.Status == "Planned" &&
                    x.FollowUpDate.Date < DateTime.Today
                        ? "Yes" : "No"
                }).ToList();

                model.Summary["Planned"] =
                    data.Count(x => x.Status == "Planned")
                        .ToString();

                model.Summary["Completed"] =
                    data.Count(x => x.Status == "Completed")
                        .ToString();

                model.Summary["Missed"] =
                    data.Count(x => x.Status == "Missed")
                        .ToString();

                model.Summary["Overdue"] =
                    data.Count(x =>
                        x.Status == "Planned" &&
                        x.FollowUpDate.Date < DateTime.Today)
                        .ToString();

                break;
            }

            case "Opportunities":
            {
                model.Columns = new()
                {
                    "Opportunity", "Customer", "Stage",
                    "Amount", "Probability", "Status",
                    "Expected Close", "Owner"
                };

                var data = (await opportunities
                    .Include(x => x.Customer)
                    .ToListAsync())
                    .Where(x => InDateRange(x.ExpectedCloseDate))
                    .ToList();

                model.Rows = data.Select(x => new[]
                {
                    x.OpportunityName,
                    x.Customer?.CustomerName ?? "",
                    x.Stage,
                    x.Amount.ToString("F2"),
                    x.Probability + "%",
                    x.Status,
                    x.ExpectedCloseDate.ToString("yyyy-MM-dd"),
                    Owner(x.AssignedTo)
                }).ToList();

                model.Summary["Total Opportunities"] =
                    data.Count.ToString();

                model.Summary["Total Amount"] =
                    data.Sum(x => x.Amount).ToString("N2");

                break;
            }

            case "Pipeline":
            {
                model.Columns = new()
                {
                    "Stage", "Owner", "Deals",
                    "Pipeline Amount", "Weighted Pipeline"
                };

                var data = (await opportunities
                    .Where(x => x.Status == "Open")
                    .ToListAsync())
                    .Where(x => InDateRange(x.ExpectedCloseDate))
                    .ToList();

                model.Rows = data
                    .GroupBy(x => new
                    {
                        x.Stage,
                        x.AssignedTo
                    })
                    .Select(g => new[]
                    {
                        g.Key.Stage,
                        Owner(g.Key.AssignedTo),
                        g.Count().ToString(),
                        g.Sum(x => x.Amount).ToString("F2"),
                        g.Sum(x =>
                            x.Amount * x.Probability / 100m)
                            .ToString("F2")
                    }).ToList();

                model.Summary["Open Deals"] =
                    data.Count.ToString();

                model.Summary["Total Pipeline"] =
                    data.Sum(x => x.Amount).ToString("N2");

                model.Summary["Weighted Pipeline"] =
                    data.Sum(x =>
                        x.Amount * x.Probability / 100m)
                        .ToString("N2");

                break;
            }

            case "Conversion":
            {
                model.Columns = new()
                {
                    "Owner", "Total Leads", "Converted",
                    "Not Converted", "Conversion Rate",
                    "Won Deals", "Lost Deals", "Won Value"
                };

                var leadData = (await leads.ToListAsync())
                    .Where(x => InDateRange(x.CreatedDate))
                    .ToList();

                var dealData =
                    (await opportunities.ToListAsync())
                    .Where(x => InDateRange(x.ExpectedCloseDate))
                    .ToList();

                var owners = leadData
                    .Select(x => x.AssignedTo)
                    .Union(dealData.Select(x => x.AssignedTo))
                    .Distinct();

                foreach (var owner in owners)
                {
                    var ownerLeads = leadData
                        .Where(x => x.AssignedTo == owner)
                        .ToList();

                    var ownerDeals = dealData
                        .Where(x => x.AssignedTo == owner)
                        .ToList();

                    int total = ownerLeads.Count;

                    int converted = ownerLeads.Count(x =>
                        x.Status == "Converted");

                    decimal rate = total == 0
                        ? 0
                        : converted * 100m / total;

                    model.Rows.Add(new[]
                    {
                        Owner(owner),
                        total.ToString(),
                        converted.ToString(),
                        (total - converted).ToString(),
                        rate.ToString("F2") + "%",
                        ownerDeals.Count(x =>
                            x.Status == "Won").ToString(),
                        ownerDeals.Count(x =>
                            x.Status == "Lost").ToString(),
                        ownerDeals.Where(x =>
                            x.Status == "Won")
                            .Sum(x => x.Amount)
                            .ToString("F2")
                    });
                }

                int convertedTotal = leadData.Count(x =>
                    x.Status == "Converted");

                model.Summary["Total Leads"] =
                    leadData.Count.ToString();

                model.Summary["Converted"] =
                    convertedTotal.ToString();

                model.Summary["Conversion Rate"] =
                    (leadData.Count == 0
                        ? 0m
                        : convertedTotal * 100m / leadData.Count)
                        .ToString("F2") + "%";

                model.Summary["Won Value"] =
                    dealData.Where(x => x.Status == "Won")
                        .Sum(x => x.Amount).ToString("N2");

                break;
            }

            case "UserActivity":
            {
                model.Columns = new()
                {
                    "User", "Calls", "Meetings",
                    "Emails", "Tasks", "Total Activities",
                    "Business Actions"
                };

                var data = (await activities.ToListAsync())
                    .Where(x => InDateRange(x.ActivityDate))
                    .ToList();

                var actionQuery = _context.AuditLogs
                    .AsNoTracking()
                    .Where(x =>
                        x.EntityName == "Customer" ||
                        x.EntityName == "Lead" ||
                        x.EntityName == "Opportunity" ||
                        x.EntityName == "FollowUp" ||
                        x.EntityName == "Activity");

                if (!isAdmin)
                {
                    actionQuery = actionQuery.Where(x =>
                        x.UserId != null &&
                        ids.Contains(x.UserId));
                }

                var actions = (await actionQuery.ToListAsync())
                    .Where(x => InDateRange(x.CreatedDate))
                    .ToList();

                foreach (var user in users)
                {
                    var userActivities = data
                        .Where(x => x.AssignedTo == user.Key)
                        .ToList();

                    model.Rows.Add(new[]
                    {
                        user.Value,
                        userActivities.Count(x =>
                            x.ActivityType == "Call").ToString(),
                        userActivities.Count(x =>
                            x.ActivityType == "Meeting").ToString(),
                        userActivities.Count(x =>
                            x.ActivityType == "Email").ToString(),
                        userActivities.Count(x =>
                            x.ActivityType == "Task").ToString(),
                        userActivities.Count.ToString(),
                        actions.Count(x =>
                            x.UserId == user.Key).ToString()
                    });
                }

                model.Summary["Total Activities"] =
                    data.Count.ToString();

                model.Summary["Business Actions"] =
                    actions.Count.ToString();

                break;
            }

            case "Audit":
            {
                model.Columns = new()
                {
                    "Date UTC", "User", "Action",
                    "Module", "Record ID", "Result",
                    "IP Address"
                };

                var data = (await _context.AuditLogs
                    .AsNoTracking()
                    .ToListAsync())
                    .Where(x => InDateRange(x.CreatedDate))
                    .ToList();

                model.Rows = data.Select(x => new[]
                {
                    x.CreatedDate.ToString("yyyy-MM-dd HH:mm:ss"),
                    Owner(x.UserId),
                    x.Action,
                    x.EntityName,
                    x.RecordId ?? "",
                    x.Result ?? "",
                    x.IpAddress ?? ""
                }).ToList();

                model.Summary["Total Audit Events"] =
                    data.Count.ToString();

                break;
            }

            default:
                return BadRequest("Invalid report type.");
        }

        // Search across report columns
        if (!string.IsNullOrWhiteSpace(search))
        {
            model.Rows = model.Rows
                .Where(row => row.Any(value =>
                    value.Contains(
                        search.Trim(),
                        StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }

        // Sort by first column
        model.Rows = sort == "desc"
            ? model.Rows.OrderByDescending(x => x[0]).ToList()
            : model.Rows.OrderBy(x => x[0]).ToList();

        model.TotalRecords = model.Rows.Count;

        // CSV export before pagination
        if (export)
        {
            var csv = new StringBuilder();

            csv.AppendLine(string.Join(",",
                model.Columns.Select(EscapeCsv)));

            foreach (var row in model.Rows)
            {
                csv.AppendLine(string.Join(",",
                    row.Select(EscapeCsv)));
            }

            var bytes = Encoding.UTF8.GetPreamble()
                .Concat(Encoding.UTF8.GetBytes(csv.ToString()))
                .ToArray();

            return File(
                bytes,
                "text/csv; charset=utf-8",
                $"AcxiomCRM_{reportType}_{DateTime.Now:yyyyMMdd}.csv");
        }

        // Pagination
        const int pageSize = 20;

        model.TotalPages = Math.Max(
            1,
            (int)Math.Ceiling(
                model.TotalRecords / (double)pageSize));

        model.Page = Math.Clamp(
            page, 1, model.TotalPages);

        model.Rows = model.Rows
            .Skip((model.Page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return View(model);
    }

    private static string EscapeCsv(string value)
    {
        value ??= "";

        // Prevent spreadsheet formula injection
        var trimmed = value.TrimStart();

        if (trimmed.StartsWith("=") ||
            trimmed.StartsWith("+") ||
            trimmed.StartsWith("-") ||
            trimmed.StartsWith("@") ||
            value.StartsWith("\t") ||
            value.StartsWith("\r") ||
            value.StartsWith("\n"))
        {
            value = "'" + value;
        }

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
