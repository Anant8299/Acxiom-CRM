using System.ComponentModel.DataAnnotations;
using AcxiomCRM.Common;
using AcxiomCRM.Models;
using AcxiomCRM.ViewModels;

namespace AcxiomCRM.DTOs;

public record FollowUpDto(
    int FollowUpId, string Subject, FollowUpType FollowUpType, DateTime FollowUpDate, FollowUpStatus Status,
    bool IsOverdue, int? CustomerId, string? CustomerName, int? LeadId, string? LeadName, int? OpportunityId,
    string? OpportunityName, string AssignedToId, string? AssignedToName, string? Remarks, DateTime? CompletedDate)
{
    public static FollowUpDto From(FollowUp f) => new(
        f.FollowUpId, f.Subject, f.FollowUpType, f.FollowUpDate, f.Status,
        f.Status == FollowUpStatus.Planned && f.FollowUpDate.Date < DateHelper.Today,
        f.CustomerId, f.Customer?.CustomerName, f.LeadId, f.Lead?.LeadName, f.OpportunityId,
        f.Opportunity?.OpportunityName, f.AssignedTo, f.AssignedUser?.FullName, f.Remarks, f.CompletedDate);
}

public class FollowUpRequest
{
    [Required(ErrorMessage = "Subject is required.")]
    [StringLength(150, ErrorMessage = "Subject cannot exceed 150 characters.")]
    public string Subject { get; set; } = "";

    public FollowUpType FollowUpType { get; set; } = FollowUpType.Call;

    [Required(ErrorMessage = "Follow-up date is required.")]
    public DateTime? FollowUpDate { get; set; }

    public int? CustomerId { get; set; }
    public int? LeadId { get; set; }
    public int? OpportunityId { get; set; }

    [StringLength(1000, ErrorMessage = "Remarks cannot exceed 1000 characters.")]
    public string? Remarks { get; set; }

    public string? AssignedTo { get; set; }

    public FollowUpFormViewModel ToForm() => new()
    {
        Subject = Subject, FollowUpType = FollowUpType, FollowUpDate = FollowUpDate, CustomerId = CustomerId,
        LeadId = LeadId, OpportunityId = OpportunityId, Remarks = Remarks, AssignedTo = AssignedTo
    };
}
