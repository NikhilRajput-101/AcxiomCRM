using System.ComponentModel.DataAnnotations;

namespace AcxiomCRM.DTOs;

public class CustomerDto
{
    [Required, StringLength(100)]
    public string CustomerName { get; set; } = "";

    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = "";

    [Required, RegularExpression(@"^[6-9][0-9]{9}$")]
    public string Phone { get; set; } = "";

    public string? CompanyName { get; set; }

    public string? Address { get; set; }

    public string? City { get; set; }

    public string? State { get; set; }

    public string? Notes { get; set; }

    [Required, RegularExpression("Active|Inactive")]
    public string Status { get; set; } = "Active";

    public string? AssignedTo { get; set; }
}

public class LeadDto
{
    [Required, StringLength(100)]
    public string LeadName { get; set; } = "";

    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = "";

    [Required, RegularExpression(@"^[6-9][0-9]{9}$")]
    public string Phone { get; set; } = "";

    public string? CompanyName { get; set; }

    public string? Source { get; set; }

    [Required, StringLength(10)]
    [RegularExpression("Low|Medium|High")]
    public string Priority { get; set; } = "Medium";

    [StringLength(2000)]
    public string? Notes { get; set; }

    [Range(typeof(decimal), "0", "999999999999")]
    public decimal ExpectedValue { get; set; }

    public string? AssignedTo { get; set; }
}

public class OpportunityDto
{
    [Required, StringLength(150)]
    public string OpportunityName { get; set; } = "";

    [Range(1, int.MaxValue)]
    public int CustomerId { get; set; }

    [Range(1, int.MaxValue)]
    public int? LeadId { get; set; }

    [Range(typeof(decimal), "0.01", "999999999999")]
    public decimal Amount { get; set; }

    [Required]
    [RegularExpression("Qualification|Proposal|Negotiation|Won|Lost")]
    public string Stage { get; set; } = "Qualification";

    [Range(0, 100)]
    public int Probability { get; set; }

    [Required]
    public DateTime ExpectedCloseDate { get; set; }

    public string? AssignedTo { get; set; }

    public string? Source { get; set; }

    public string? Notes { get; set; }
}

public record CustomerResponseDto(
    int CustomerId,
    string CustomerCode,
    string CustomerName,
    string Email,
    string Phone,
    string? CompanyName,
    string Status,
    string? AssignedTo,
    DateTime CreatedDate,
    string? Address,
    string? City,
    string? State,
    string? Notes);

public record LeadResponseDto(
    int LeadId,
    string LeadCode,
    string LeadName,
    string Email,
    string Phone,
    string? Source,
    string Status,
    decimal ExpectedValue,
    string? AssignedTo,
    string? CompanyName,
    string Priority,
    string? Notes,
    DateTime CreatedDate);

public record OpportunityResponseDto(
    int OpportunityId,
    string OpportunityName,
    int CustomerId,
    int? LeadId,
    decimal Amount,
    string Stage,
    int Probability,
    string Status,
    DateTime ExpectedCloseDate,
    string? AssignedTo);