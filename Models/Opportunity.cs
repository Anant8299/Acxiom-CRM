using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AcxiomCRM.Models;

public class Opportunity : IAssignable
{
    public int OpportunityId { get; set; }
    [Required, MaxLength(150)] public string OpportunityName { get; set; } = string.Empty;
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int? LeadId { get; set; }
    public Lead? Lead { get; set; }
    public decimal Amount { get; set; }
    public OpportunityStage Stage { get; set; } = OpportunityStage.Qualification;
    public int Probability { get; set; }
    public DateTime ExpectedCloseDate { get; set; }
    public OpportunityStatus Status { get; set; } = OpportunityStatus.Open;
    [MaxLength(50)] public string? Source { get; set; }
    [MaxLength(1000)] public string? Notes { get; set; }
    [Required] public string AssignedTo { get; set; } = string.Empty;
    public ApplicationUser? AssignedUser { get; set; }
    public DateTime CreatedDate { get; set; }
    [Required] public string CreatedBy { get; set; } = string.Empty;
    public DateTime? ModifiedDate { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? ClosedDate { get; set; }

    public ICollection<FollowUp> FollowUps { get; set; } = new List<FollowUp>();

    [NotMapped] public decimal WeightedAmount => Amount * Probability / 100m;
    [NotMapped] public bool IsActive => Stage != OpportunityStage.Won && Stage != OpportunityStage.Lost;

    public static OpportunityStatus StatusFor(OpportunityStage stage) => stage switch
    {
        OpportunityStage.Won => OpportunityStatus.Won,
        OpportunityStage.Lost => OpportunityStatus.Lost,
        _ => OpportunityStatus.Open
    };
}
