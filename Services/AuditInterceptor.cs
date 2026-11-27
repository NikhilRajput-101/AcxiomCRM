
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using AcxiomCRM.Models;

namespace AcxiomCRM.Services;

public class AuditInterceptor : SaveChangesInterceptor
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public AuditInterceptor(
        IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private void CaptureChanges(DbContext? context)
    {
        if (context == null)
            return;

        var http = _httpContextAccessor.HttpContext;

        if (http == null)
            return;

        context.ChangeTracker.DetectChanges();

        var entries = context.ChangeTracker.Entries()
            .Where(x =>
                x.State == EntityState.Added ||
                x.State == EntityState.Modified ||
                x.State == EntityState.Deleted)
            .ToList();

        if (entries.Any(x =>
            x.Entity is AuditLog &&
            x.State != EntityState.Added))
        {
            throw new InvalidOperationException(
                "Audit records cannot be modified or deleted.");
        }

        var logs = new List<AuditLog>();

        foreach (var entry in entries)
        {
            if (entry.Entity is AuditLog)
                continue;

            string entityName =
                entry.Metadata.ClrType.Name;

            bool isCrmEntity =
                entry.Entity is Customer ||
                entry.Entity is Lead ||
                entry.Entity is Opportunity ||
                entry.Entity is FollowUp ||
                entry.Entity is AcxiomCRM.Models.Activity ||
                entry.Entity is TeamMember;

            bool isIdentityUser =
                entry.Entity is IdentityUser;

            bool isUserRole =
                entry.Entity is IdentityUserRole<string>;

            if (!isCrmEntity &&
                !isIdentityUser &&
                !isUserRole)
                continue;

            var oldValues =
                new Dictionary<string, object?>();

            var newValues =
                new Dictionary<string, object?>();

            var keys = new List<string>();

            foreach (var property in entry.Properties)
            {
                string name = property.Metadata.Name;

                if (property.Metadata.IsPrimaryKey() &&
                    !property.IsTemporary)
                {
                    keys.Add(
                        property.CurrentValue?.ToString() ?? "");
                }

                // Only allow safe Identity fields.
                if (isIdentityUser &&
                    name != "Email" &&
                    name != "LockoutEnd" &&
                    name != "LockoutEnabled" &&
                    name != "AccessFailedCount" &&
                    name != "EmailConfirmed")
                {
                    continue;
                }

                if (entry.State == EntityState.Modified &&
                    !property.IsModified)
                    continue;

                if (property.IsTemporary)
                    continue;

                if (entry.State != EntityState.Added)
                {
                    oldValues[name] =
                        property.OriginalValue;
                }

                if (entry.State != EntityState.Deleted)
                {
                    newValues[name] =
                        property.CurrentValue;
                }
            }

            if (oldValues.Count == 0 &&
                newValues.Count == 0)
                continue;

            string action = entry.State switch
            {
                EntityState.Added => "Create",
                EntityState.Modified => "Update",
                EntityState.Deleted => "Delete",
                _ => "Unknown"
            };

            if (isUserRole)
                action = "Role Change";

            if (isIdentityUser &&
                entry.State == EntityState.Modified)
                action = "Security";

            logs.Add(new AuditLog
            {
                UserId = http.User.FindFirstValue(
                    ClaimTypes.NameIdentifier),

                Action = action,
                EntityName = entityName,

                RecordId = keys.Count > 0
                    ? string.Join(",", keys)
                    : null,

                OldValue = oldValues.Count > 0
                    ? JsonSerializer.Serialize(oldValues)
                    : null,

                NewValue = newValues.Count > 0
                    ? JsonSerializer.Serialize(newValues)
                    : null,

                CreatedDate = DateTime.UtcNow,

                IpAddress = http.Connection
                    .RemoteIpAddress?.ToString(),

                Result = "Success"
            });
        }

        if (logs.Count > 0)
        {
            context.Set<AuditLog>().AddRange(logs);
        }
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        CaptureChanges(eventData.Context);

        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>>
        SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
    {
        CaptureChanges(eventData.Context);

        return base.SavingChangesAsync(
            eventData,
            result,
            cancellationToken);
    }
}
