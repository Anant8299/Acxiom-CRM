using System.ComponentModel.DataAnnotations;
using AcxiomCRM.Models;
using AcxiomCRM.Validation;
using AcxiomCRM.ViewModels;

namespace AcxiomCRM.DTOs;

public record LeadDto(
    int LeadId, string LeadCode, string LeadName, string? Email, string? Phone, string? CompanyName,
    LeadSource Source, LeadStatus Status, LeadPriority Priority, decimal ExpectedValue, string AssignedToId,
    string? AssignedToName, string? Notes, DateTime CreatedDate, DateTime? ModifiedDate,
    int? ConvertedCustomerId, int? ConvertedOpportunityId, DateTime? ConvertedDate)
{
    public static LeadDto From(Lead l) => new(
        l.LeadId, l.LeadCode, l.LeadName, l.Email, l.Phone, l.CompanyName, l.Source, l.Status, l.Priority,
        l.ExpectedValue, l.AssignedTo, l.AssignedUser?.FullName, l.Notes, l.CreatedDate, l.ModifiedDate,
        l.ConvertedCustomerId, l.ConvertedOpportunityId, l.ConvertedDate);
}

/// <summary>Audit snapshot for an opportunity created during lead conversion.</summary>
public record LeadConvertedOpportunityDto(
    int OpportunityId, string OpportunityName, int CustomerId, int? LeadId, decimal Amount, OpportunityStage Stage,
    int Probability, DateTime ExpectedCloseDate, OpportunityStatus Status, string AssignedToId);

public class LeadRequest
{
    [Required(ErrorMessage = "Lead Name is required.")]
    [StringLength(100, ErrorMessage = "Lead Name cannot exceed 100 characters.")]
    public string LeadName { get; set; } = "";

    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(150)]
    public string? Email { get; set; }

    [IndianPhone]
    public string? Phone { get; set; }

    [StringLength(150)] public string? CompanyName { get; set; }
    public LeadSource Source { get; set; } = LeadSource.Website;
    public LeadStatus Status { get; set; } = LeadStatus.New;
    public LeadPriority Priority { get; set; } = LeadPriority.Medium;

    [Range(0, 10000000, ErrorMessage = "Expected Value must be between 0 and 10,000,000.")]
    public decimal ExpectedValue { get; set; }

    public string? AssignedTo { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }

    public LeadFormViewModel ToForm(int id = 0) => new()
    {
        LeadId = id, LeadName = LeadName, Email = Email, Phone = Phone, CompanyName = CompanyName, Source = Source,
        Status = Status, Priority = Priority, ExpectedValue = ExpectedValue, AssignedTo = AssignedTo, Notes = Notes
    };
}
