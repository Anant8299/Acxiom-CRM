using System.ComponentModel.DataAnnotations;

namespace AcxiomCRM.Models;

public class Customer : IAssignable
{
    public int CustomerId { get; set; }
    [Required, MaxLength(20)] public string CustomerCode { get; set; } = string.Empty;
    [Required, MaxLength(100)] public string CustomerName { get; set; } = string.Empty;
    [Required, MaxLength(150)] public string Email { get; set; } = string.Empty;
    [Required, MaxLength(10)] public string Phone { get; set; } = string.Empty;
    [MaxLength(150)] public string? CompanyName { get; set; }
    [MaxLength(250)] public string? Address { get; set; }
    [MaxLength(60)] public string? City { get; set; }
    [MaxLength(60)] public string? State { get; set; }
    public CustomerStatus Status { get; set; } = CustomerStatus.Active;
    [Required] public string AssignedTo { get; set; } = string.Empty;
    public ApplicationUser? AssignedUser { get; set; }
    [MaxLength(1000)] public string? Notes { get; set; }
    public DateTime CreatedDate { get; set; }
    [Required] public string CreatedBy { get; set; } = string.Empty;
    public DateTime? ModifiedDate { get; set; }
    public bool IsDeleted { get; set; }

    public ICollection<Opportunity> Opportunities { get; set; } = new List<Opportunity>();
    public ICollection<FollowUp> FollowUps { get; set; } = new List<FollowUp>();
    public ICollection<Activity> Activities { get; set; } = new List<Activity>();
}
