using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace AcxiomCRM.Models;

[Index(nameof(ManagerId), nameof(SalesExecutiveId), IsUnique = true)]
public class TeamMember
{
    public int TeamMemberId { get; set; }

    [Required]
    [StringLength(255)]
    public string ManagerId { get; set; } = "";

    [Required]
    [StringLength(255)]
    public string SalesExecutiveId { get; set; } = "";
}