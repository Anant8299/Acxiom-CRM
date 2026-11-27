using System.ComponentModel.DataAnnotations;
using AcxiomCRM.Common;
using AcxiomCRM.Models;
using AcxiomCRM.Validation;

namespace AcxiomCRM.ViewModels;

public class OpportunityListQuery : ListQuery
{
    public OpportunityStage? Stage { get; set; }
    public OpportunityStatus? Status { get; set; }
    public string? AssignedTo { get; set; }
}

public class OpportunityListItem
{
    public int OpportunityId { get; set; }
    public string OpportunityName { get; set; } = "";
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public int? LeadId { get; set; }
    public decimal Amount { get; set; }
    public OpportunityStage Stage { get; set; }
    public int Probability { get; set; }
    public decimal WeightedAmount => Amount * Probability / 100m;
    public DateTime ExpectedCloseDate { get; set; }
    public OpportunityStatus Status { get; set; }
    public string AssignedToId { get; set; } = "";
    public string AssignedToName { get; set; } = "";
    public DateTime CreatedDate { get; set; }
}

public class OpportunityIndexViewModel
{
    public OpportunityListQuery Query { get; set; } = new();
    public PagedResult<OpportunityListItem> Result { get; set; } = new();
    public List<UserOption> Users { get; set; } = new();
}

public class OpportunityFormViewModel
{
    public int OpportunityId { get; set; }

    [Required(ErrorMessage = "Opportunity Name is required.")]
    [StringLength(150, ErrorMessage = "Opportunity Name cannot exceed 150 characters.")]
    [Display(Name = "Opportunity Name")]
    public string OpportunityName { get; set; } = "";

    [Required(ErrorMessage = "Select a valid customer.")]
    [Display(Name = "Customer")]
    public int? CustomerId { get; set; }

    [Display(Name = "Lead")]
    public int? LeadId { get; set; }

    [Required(ErrorMessage = "Amount is required.")]
    [Range(typeof(decimal), "0", "999999999", ErrorMessage = "Opportunity Amount must be greater than 0.")]
    public decimal? Amount { get; set; }

    [Required(ErrorMessage = "Stage is required.")]
    public OpportunityStage Stage { get; set; } = OpportunityStage.Qualification;

    [Required(ErrorMessage = "Probability is required.")]
    [Range(0, 100, ErrorMessage = "Probability must be between 0 and 100.")]
    public int? Probability { get; set; }

    [Required(ErrorMessage = "Expected Close Date is required.")]
    [DataType(DataType.Date)]
    [NotInPast(ClientOnly = true, ErrorMessage = "Expected Close Date cannot be in the past.")]
    [Display(Name = "Expected Close Date")]
    public DateTime? ExpectedCloseDate { get; set; }

    [StringLength(50, ErrorMessage = "Source cannot exceed 50 characters.")]
    public string? Source { get; set; }

    [Display(Name = "Assigned To")]
    public string? AssignedTo { get; set; }

    [StringLength(1000, ErrorMessage = "Notes cannot exceed 1000 characters.")]
    public string? Notes { get; set; }

    public OpportunityStatus? Status { get; set; }

    /// <summary>Dropdown options (not posted).</summary>
    public List<UserOption> AssignableUsers { get; set; } = new();
    public List<UserOption> Customers { get; set; } = new();
    public List<UserOption> Leads { get; set; } = new();

    public static OpportunityFormViewModel From(Opportunity o) => new()
    {
        OpportunityId = o.OpportunityId, OpportunityName = o.OpportunityName, CustomerId = o.CustomerId, LeadId = o.LeadId,
        Amount = o.Amount, Stage = o.Stage, Probability = o.Probability, ExpectedCloseDate = o.ExpectedCloseDate,
        Source = o.Source, AssignedTo = o.AssignedTo, Notes = o.Notes, Status = o.Status
    };
}

public class OpportunityDetailsViewModel
{
    public Opportunity Opportunity { get; set; } = null!;
    public List<FollowUp> FollowUps { get; set; } = new();
    /// <summary>Null when the viewer may not see audit history (SalesExecutive).</summary>
    public List<AuditLog>? History { get; set; }
}

public class PipelineColumn
{
    public OpportunityStage Stage { get; set; }
    public List<Opportunity> Items { get; set; } = new();
    public int Count => Items.Count;
    public decimal Total => Items.Sum(i => i.Amount);
    public decimal WeightedTotal => Items.Sum(i => i.WeightedAmount);
}

public class PipelineViewModel
{
    public List<PipelineColumn> Columns { get; set; } = new();
    public decimal TotalOpen { get; set; }
    public decimal WeightedOpen { get; set; }
}
