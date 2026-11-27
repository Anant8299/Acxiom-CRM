using System.ComponentModel.DataAnnotations;

namespace AcxiomCRM.Models;

public class Lead : IAssignable
{
    public int LeadId { get; set; }
    [Required, MaxLength(20)] public string LeadCode { get; set; } = string.Empty;
    [Required, MaxLength(100)] public string LeadName { get; set; } = string.Empty;
    [MaxLength(150)] public string? Email { get; set; }
    [MaxLength(10)] public string? Phone { get; set; }
    [MaxLength(150)] public string? CompanyName { get; set; }
    public LeadSource Source { get; set; }
    public LeadStatus Status { get; set; } = LeadStatus.New;
    public LeadPriority Priority { get; set; } = LeadPriority.Medium;
    public decimal ExpectedValue { get; set; }
    [MaxLength(1000)] public string? Notes { get; set; }
    [Required] public string AssignedTo { get; set; } = string.Empty;
    public ApplicationUser? AssignedUser { get; set; }
    public DateTime CreatedDate { get; set; }
    [Required] public string CreatedBy { get; set; } = string.Empty;
    public DateTime? ModifiedDate { get; set; }
    public bool IsDeleted { get; set; }
    public int? ConvertedCustomerId { get; set; }
    public Customer? ConvertedCustomer { get; set; }
    public int? ConvertedOpportunityId { get; set; }
    public Opportunity? ConvertedOpportunity { get; set; }
    public DateTime? ConvertedDate { get; set; }

    public ICollection<Opportunity> Opportunities { get; set; } = new List<Opportunity>();
    public ICollection<FollowUp> FollowUps { get; set; } = new List<FollowUp>();
    public ICollection<Activity> Activities { get; set; } = new List<Activity>();
}
