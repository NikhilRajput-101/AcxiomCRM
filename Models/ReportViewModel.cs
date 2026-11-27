
namespace AcxiomCRM.Models;

public class ReportViewModel
{
    public string ReportType { get; set; } = "Customers";

    public List<string> Columns { get; set; } = new();

    public List<string[]> Rows { get; set; } = new();

    public string? Search { get; set; }

    public DateTime? FromDate { get; set; }

    public DateTime? ToDate { get; set; }

    public string Sort { get; set; } = "asc";

    public int Page { get; set; } = 1;

    public int TotalPages { get; set; }

    public int TotalRecords { get; set; }

    public Dictionary<string, string> Summary
    {
        get;
        set;
    } = new();
}
