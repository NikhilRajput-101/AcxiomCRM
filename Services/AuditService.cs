
using System.Security.Claims;
using AcxiomCRM.Data;
using AcxiomCRM.Models;

namespace AcxiomCRM.Services;

public class AuditService
{
    private readonly ApplicationDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public AuditService(
        ApplicationDbContext context,
        IHttpContextAccessor httpContextAccessor)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task LogAsync(
        string action,
        string entityName,
        string? recordId = null,
        string? oldValue = null,
        string? newValue = null,
        string result = "Success",
        string? userId = null)
    {
        var httpContext = _httpContextAccessor.HttpContext;

        var audit = new AuditLog
        {
            UserId = userId ??
                httpContext?.User.FindFirstValue(
                    ClaimTypes.NameIdentifier),

            Action = action,
            EntityName = entityName,
            RecordId = recordId,
            OldValue = oldValue,
            NewValue = newValue,
            Result = result,
            CreatedDate = DateTime.UtcNow,

            IpAddress = httpContext?
                .Connection.RemoteIpAddress?.ToString()
        };

        _context.AuditLogs.Add(audit);

        await _context.SaveChangesAsync();
    }
}
