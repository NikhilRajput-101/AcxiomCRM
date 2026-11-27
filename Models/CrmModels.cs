using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace AcxiomCRM.Models;

[Index(nameof(Email), IsUnique = true)]
[Index(nameof(Phone), IsUnique = true)]
[Index(nameof(CustomerCode), IsUnique = true)]
public class Customer
{
    public int CustomerId { get; set; }

    [Required, StringLength(50)]
    public string CustomerCode { get; set; } = Guid.NewGuid().ToString("N");

    [Required, StringLength(100)]
    public string CustomerName { get; set; } = "";

    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = "";

    [Required, RegularExpression(@"^[6-9][0-9]{9}$"), StringLength(10)]
    public string Phone { get; set; } = "";

    public string? CompanyName { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }

    [Required, RegularExpression("Active|Inactive")]
    public string Status { get; set; } = "Active";

    public DateTime CreatedDate { get; set; } = DateTime.Now;
    public string? CreatedBy { get; set; }
    public string? AssignedTo { get; set; }
    public string? Notes { get; set; }
}

[Index(nameof(LeadCode), IsUnique = true)]
public class Lead
{
    public int LeadId { get; set; }

    [Required, StringLength(50)]
    public string LeadCode { get; set; } = Guid.NewGuid().ToString("N");

    [Required, StringLength(100)]
    public string LeadName { get; set; } = "";

    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = "";

    [Required, RegularExpression(@"^[6-9][0-9]{9}$")]
    public string Phone { get; set; } = "";

    public string? CompanyName { get; set; }
    public string? Source { get; set; }

    [Required, RegularExpression("New|Contacted|Qualified|Lost|Converted")]
    public string Status { get; set; } = "New";

    [Required, StringLength(10), RegularExpression("Low|Medium|High")]
    public string Priority { get; set; } = "Medium";

    [StringLength(2000)]
    public string? Notes { get; set; }

    [Precision(18, 2)]
    [Range(typeof(decimal), "0", "999999999999")]
    public decimal ExpectedValue { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.Now;
    public string? AssignedTo { get; set; }
}

public class Opportunity : IValidatableObject
{
    public int OpportunityId { get; set; }

    [Required, StringLength(150)]
    public string OpportunityName { get; set; } = "";

    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public int? LeadId { get; set; }
    public Lead? Lead { get; set; }

    [Precision(18, 2)]
    [Range(typeof(decimal), "0.01", "999999999999",
        ErrorMessage = "Amount must be greater than zero and within the allowed limit.")]
    public decimal Amount { get; set; }

    [Required, RegularExpression("Qualification|Proposal|Negotiation|Won|Lost")]
    public string Stage { get; set; } = "Qualification";

    [Range(0, 100,
        ErrorMessage = "Probability must be between 0 and 100.")]
    public int Probability { get; set; }

    [DataType(DataType.Date)]
    public DateTime ExpectedCloseDate { get; set; } = DateTime.Today;

    [Required, RegularExpression("Open|Won|Lost")]
    public string Status { get; set; } = "Open";

    public DateTime CreatedDate { get; set; } = DateTime.Now;

    public string? AssignedTo { get; set; }
    public string? Source { get; set; }
    public string? Notes { get; set; }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext context)
    {
        if (Stage != "Won" &&
            Stage != "Lost" &&
            ExpectedCloseDate.Date < DateTime.Today)
        {
            yield return new ValidationResult(
                "Expected close date cannot be in the past for open opportunities.",
                new[] { nameof(ExpectedCloseDate) });
        }
    }
}

public class FollowUp
{
    public int FollowUpId { get; set; }

    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public int? LeadId { get; set; }
    public Lead? Lead { get; set; }

    public int? OpportunityId { get; set; }
    public Opportunity? Opportunity { get; set; }

    [Required, StringLength(150)]
    public string Subject { get; set; } = "";

    [DataType(DataType.Date)]
    public DateTime FollowUpDate { get; set; } = DateTime.Today;

    [Required]
    public string FollowUpType { get; set; } = "Call";

    public string? Remarks { get; set; }

    [Required, RegularExpression("Planned|Completed|Missed|Cancelled")]
    public string Status { get; set; } = "Planned";

    public string? AssignedTo { get; set; }
}

public class Activity
{
    public int ActivityId { get; set; }

    [Required, RegularExpression("Call|Meeting|Email|Task")]
    public string ActivityType { get; set; } = "Call";

    [Required, StringLength(150)]
    public string Subject { get; set; } = "";

    public string? Description { get; set; }

    [DataType(DataType.Date)]
    public DateTime ActivityDate { get; set; } = DateTime.Today;

    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public int? LeadId { get; set; }
    public Lead? Lead { get; set; }

    public string? AssignedTo { get; set; }

    [Required, RegularExpression("Pending|Completed|Cancelled")]
    public string Status { get; set; } = "Pending";
}

public class AuditLog
{
    public int AuditLogId { get; set; }
    public string? UserId { get; set; }

    [Required]
    public string Action { get; set; } = "";

    [Required]
    public string EntityName { get; set; } = "";

    public string? RecordId { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.Now;
    public string? IpAddress { get; set; }
    public string? Result { get; set; }
}
