using System.ComponentModel.DataAnnotations;
using AcxiomCRM.Common;
using AcxiomCRM.Models;
using AcxiomCRM.Validation;

namespace AcxiomCRM.ViewModels;

public class LeadListQuery : ListQuery
{
    public LeadStatus? Status { get; set; }
    public LeadSource? Source { get; set; }
    public string? AssignedTo { get; set; }
}

public class LeadListItem
{
    public int LeadId { get; set; }
    public string LeadCode { get; set; } = "";
    public string LeadName { get; set; } = "";
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? CompanyName { get; set; }
    public LeadSource Source { get; set; }
    public LeadStatus Status { get; set; }
    public LeadPriority Priority { get; set; }
    public decimal ExpectedValue { get; set; }
    public string AssignedToId { get; set; } = "";
    public string AssignedToName { get; set; } = "";
    public DateTime CreatedDate { get; set; }
    public int? ConvertedCustomerId { get; set; }
}

public class LeadIndexViewModel
{
    public LeadListQuery Query { get; set; } = new();
    public PagedResult<LeadListItem> Result { get; set; } = new();
    public List<UserOption> Users { get; set; } = new();
}

public class LeadFormViewModel
{
    public int LeadId { get; set; }
    public string? LeadCode { get; set; }

    [Required(ErrorMessage = "Lead Name is required.")]
    [StringLength(100, ErrorMessage = "Lead Name cannot exceed 100 characters.")]
    [Display(Name = "Lead Name")]
    public string LeadName { get; set; } = "";

    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(150, ErrorMessage = "Email cannot exceed 150 characters.")]
    public string? Email { get; set; }

    [IndianPhone]
    [StringLength(10, ErrorMessage = "Enter a valid phone number.")]
    public string? Phone { get; set; }

    [StringLength(150, ErrorMessage = "Company Name cannot exceed 150 characters.")]
    [Display(Name = "Company Name")]
    public string? CompanyName { get; set; }

    [Required(ErrorMessage = "Source is required.")]
    public LeadSource Source { get; set; } = LeadSource.Website;

    [Required(ErrorMessage = "Status is required.")]
    public LeadStatus Status { get; set; } = LeadStatus.New;

    [Required(ErrorMessage = "Priority is required.")]
    public LeadPriority Priority { get; set; } = LeadPriority.Medium;

    [Range(0, 10000000, ErrorMessage = "Expected Value must be between 0 and 10,000,000.")]
    [Display(Name = "Expected Value")]
    public decimal ExpectedValue { get; set; }

    [Display(Name = "Assigned To")]
    public string? AssignedTo { get; set; }

    [StringLength(1000, ErrorMessage = "Notes cannot exceed 1000 characters.")]
    public string? Notes { get; set; }

    /// <summary>Dropdown options (not posted).</summary>
    public List<UserOption> AssignableUsers { get; set; } = new();
    public IReadOnlyList<LeadStatus> StatusOptions { get; set; } = LeadWorkflow.InitialStatuses;

    public static LeadFormViewModel From(Lead l) => new()
    {
        LeadId = l.LeadId, LeadCode = l.LeadCode, LeadName = l.LeadName, Email = l.Email, Phone = l.Phone,
        CompanyName = l.CompanyName, Source = l.Source, Status = l.Status, Priority = l.Priority,
        ExpectedValue = l.ExpectedValue, AssignedTo = l.AssignedTo, Notes = l.Notes,
        StatusOptions = LeadWorkflow.EditOptions(l.Status)
    };
}

public class LeadDetailsViewModel
{
    public Lead Lead { get; set; } = null!;
    public List<Opportunity> Opportunities { get; set; } = new();
    public List<FollowUp> FollowUps { get; set; } = new();
    public List<Activity> Activities { get; set; } = new();
    /// <summary>Null when the viewer may not see audit history (SalesExecutive).</summary>
    public List<AuditLog>? History { get; set; }
}

/// <summary>Lead conversion form. Conditional rules (new vs existing customer, optional opportunity) are checked in LeadService.</summary>
public class LeadConvertViewModel
{
    public const string ModeNew = "new";
    public const string ModeExisting = "existing";

    public int LeadId { get; set; }
    public string? LeadCode { get; set; }
    public string? LeadName { get; set; }

    public string CustomerMode { get; set; } = ModeNew;

    [StringLength(100, ErrorMessage = "Customer Name cannot exceed 100 characters.")]
    [Display(Name = "Customer Name")]
    public string? CustomerName { get; set; }

    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(150, ErrorMessage = "Email cannot exceed 150 characters.")]
    [Display(Name = "Email")]
    public string? CustomerEmail { get; set; }

    [IndianPhone]
    [Display(Name = "Phone")]
    public string? CustomerPhone { get; set; }

    [StringLength(150, ErrorMessage = "Company Name cannot exceed 150 characters.")]
    [Display(Name = "Company Name")]
    public string? CustomerCompany { get; set; }

    [Display(Name = "Existing Customer")]
    public int? ExistingCustomerId { get; set; }

    [Display(Name = "Also create opportunity")]
    public bool CreateOpportunity { get; set; }

    [StringLength(150, ErrorMessage = "Opportunity Name cannot exceed 150 characters.")]
    [Display(Name = "Opportunity Name")]
    public string? OpportunityName { get; set; }

    [Range(0.01, 1000000000, ErrorMessage = "Opportunity Amount must be greater than 0.")]
    [Display(Name = "Amount")]
    public decimal? OpportunityAmount { get; set; }

    [Range(0, 100, ErrorMessage = "Probability must be between 0 and 100.")]
    public int? Probability { get; set; }

    [DataType(DataType.Date)]
    [NotInPast(ClientOnly = true, ErrorMessage = "Expected Close Date cannot be in the past.")]
    [Display(Name = "Expected Close Date")]
    public DateTime? ExpectedCloseDate { get; set; }

    /// <summary>Dropdown options (not posted).</summary>
    public List<UserOption> Customers { get; set; } = new();
}
