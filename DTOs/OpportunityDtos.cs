using System.ComponentModel.DataAnnotations;
using AcxiomCRM.Models;
using AcxiomCRM.ViewModels;

namespace AcxiomCRM.DTOs;

public record OpportunityDto(
    int OpportunityId, string OpportunityName, int CustomerId, string? CustomerName, int? LeadId, decimal Amount,
    OpportunityStage Stage, int Probability, decimal WeightedAmount, DateTime ExpectedCloseDate, OpportunityStatus Status,
    string? Source, string? Notes, string AssignedToId, string? AssignedToName, DateTime CreatedDate,
    DateTime? ModifiedDate, DateTime? ClosedDate)
{
    public static OpportunityDto From(Opportunity o) => new(
        o.OpportunityId, o.OpportunityName, o.CustomerId, o.Customer?.CustomerName, o.LeadId, o.Amount, o.Stage,
        o.Probability, o.WeightedAmount, o.ExpectedCloseDate, o.Status, o.Source, o.Notes, o.AssignedTo,
        o.AssignedUser?.FullName, o.CreatedDate, o.ModifiedDate, o.ClosedDate);
}

/// <summary>
/// API body. Annotations are limited to required/length checks so the business rules
/// (amount, probability, close date) are reported together by the service.
/// </summary>
public class OpportunityRequest
{
    [Required(ErrorMessage = "Opportunity Name is required.")]
    [StringLength(150, ErrorMessage = "Opportunity Name cannot exceed 150 characters.")]
    public string OpportunityName { get; set; } = "";

    [Required(ErrorMessage = "Select a valid customer.")]
    public int? CustomerId { get; set; }

    public int? LeadId { get; set; }
    public decimal Amount { get; set; }
    public OpportunityStage Stage { get; set; } = OpportunityStage.Qualification;
    public int Probability { get; set; }

    [Required(ErrorMessage = "Expected Close Date is required.")]
    public DateTime? ExpectedCloseDate { get; set; }

    [StringLength(50)] public string? Source { get; set; }
    public string? AssignedTo { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }

    public OpportunityFormViewModel ToForm(int id = 0) => new()
    {
        OpportunityId = id, OpportunityName = OpportunityName, CustomerId = CustomerId, LeadId = LeadId, Amount = Amount,
        Stage = Stage, Probability = Probability, ExpectedCloseDate = ExpectedCloseDate, Source = Source,
        AssignedTo = AssignedTo, Notes = Notes
    };
}
