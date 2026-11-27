using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace AcxiomCRM.Models;

public class ApplicationUser : IdentityUser
{
    [Required, MaxLength(100)]
    public string FullName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public string? ManagerId { get; set; }
    public ApplicationUser? Manager { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}
