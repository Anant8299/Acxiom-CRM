using System.ComponentModel.DataAnnotations;
using AcxiomCRM.Common;
using AcxiomCRM.DTOs;
using AcxiomCRM.Models;
using AcxiomCRM.Validation;

namespace AcxiomCRM.ViewModels;

public class FollowUpListQuery : ListQuery
{
    /// <summary>all | pending | overdue | completed</summary>
    public string? Tab { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public FollowUpStatus? Status { get; set; }
    public string? AssignedTo { get; set; }
    public int? CustomerId { get; set; }
    public int? LeadId { get; set; }
    public bool Overdue { get; set; }
}

public class FollowUpIndexViewModel
{
    public FollowUpListQuery Query { get; set; } = new();
    public PagedResult<FollowUpDto> Result { get; set; } = new();
    public List<UserOption> Users { get; set; } = new();
    public List<UserOption> Customers { get; set; } = new();
    public List<UserOption> Leads { get; set; } = new();
}

/// <summary>Shared fields for create and edit forms.</summary>
public class FollowUpFormViewModel
{
    public int FollowUpId { get; set; }
    public bool IsEdit => FollowUpId > 0;
    public FollowUpStatus Status { get; set; } = FollowUpStatus.Planned;

    [Display(Name = "Customer")] public int? CustomerId { get; set; }
    [Display(Name = "Lead")] public int? LeadId { get; set; }
    [Display(Name = "Opportunity")] public int? OpportunityId { get; set; }

    [Required(ErrorMessage = "Follow-up date is required.")]
    [DataType(DataType.Date)]
    [NotInPast(ClientOnly = true, ErrorMessage = "Follow-up date cannot be earlier than today.")]
    [Display(Name = "Follow-up Date")]
    public DateTime? FollowUpDate { get; set; }

    [Required(ErrorMessage = "Subject is required.")]
    [StringLength(150, ErrorMessage = "Subject cannot exceed 150 characters.")]
    public string Subject { get; set; } = "";

    [Required(ErrorMessage = "Follow-up type is required.")]
    [Display(Name = "Type")]
    public FollowUpType FollowUpType { get; set; } = FollowUpType.Call;

    [StringLength(1000, ErrorMessage = "Remarks cannot exceed 1000 characters.")]
    public string? Remarks { get; set; }

    [Display(Name = "Assigned To")]
    public string? AssignedTo { get; set; }

    public List<UserOption> AssignableUsers { get; set; } = new();
    public List<UserOption> Customers { get; set; } = new();
    public List<UserOption> Leads { get; set; } = new();
    public List<UserOption> Opportunities { get; set; } = new();

    public static FollowUpFormViewModel From(FollowUp f) => new()
    {
        FollowUpId = f.FollowUpId, Status = f.Status, CustomerId = f.CustomerId, LeadId = f.LeadId,
        OpportunityId = f.OpportunityId, FollowUpDate = f.FollowUpDate, Subject = f.Subject,
        FollowUpType = f.FollowUpType, Remarks = f.Remarks, AssignedTo = f.AssignedTo
    };
}
