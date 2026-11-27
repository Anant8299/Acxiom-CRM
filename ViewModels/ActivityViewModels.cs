using System.ComponentModel.DataAnnotations;
using AcxiomCRM.Common;
using AcxiomCRM.Models;

namespace AcxiomCRM.ViewModels;

public class ActivityListQuery : ListQuery
{
    public ActivityType? Type { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public ActivityStatus? Status { get; set; }
    public string? AssignedTo { get; set; }
}

public class ActivityListItem
{
    public int ActivityId { get; set; }
    public ActivityType ActivityType { get; set; }
    public string Subject { get; set; } = "";
    public DateTime ActivityDate { get; set; }
    public ActivityStatus Status { get; set; }
    public int? CustomerId { get; set; }
    public string? CustomerName { get; set; }
    public int? LeadId { get; set; }
    public string? LeadName { get; set; }
    public string AssignedToName { get; set; } = "";
}

public class ActivityIndexViewModel
{
    public ActivityListQuery Query { get; set; } = new();
    public PagedResult<ActivityListItem> Result { get; set; } = new();
    public List<UserOption> Users { get; set; } = new();
}

public class ActivityFormViewModel
{
    public int ActivityId { get; set; }

    [Required(ErrorMessage = "Activity type is required.")]
    [Display(Name = "Type")]
    public ActivityType ActivityType { get; set; } = ActivityType.Call;

    [Required(ErrorMessage = "Subject is required.")]
    [StringLength(150, ErrorMessage = "Subject cannot exceed 150 characters.")]
    public string Subject { get; set; } = "";

    [StringLength(1000, ErrorMessage = "Description cannot exceed 1000 characters.")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Activity date is required.")]
    [DataType(DataType.Date)]
    [Display(Name = "Activity Date")]
    public DateTime? ActivityDate { get; set; }

    [Required(ErrorMessage = "Status is required.")]
    public ActivityStatus Status { get; set; } = ActivityStatus.Planned;

    [Display(Name = "Customer")] public int? CustomerId { get; set; }
    [Display(Name = "Lead")] public int? LeadId { get; set; }

    [Display(Name = "Assigned To")]
    public string? AssignedTo { get; set; }

    public List<UserOption> AssignableUsers { get; set; } = new();
    public List<UserOption> Customers { get; set; } = new();
    public List<UserOption> Leads { get; set; } = new();

    public static ActivityFormViewModel From(Activity a) => new()
    {
        ActivityId = a.ActivityId, ActivityType = a.ActivityType, Subject = a.Subject, Description = a.Description,
        ActivityDate = a.ActivityDate, Status = a.Status, CustomerId = a.CustomerId, LeadId = a.LeadId,
        AssignedTo = a.AssignedTo
    };
}
