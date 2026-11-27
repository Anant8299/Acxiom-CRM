using System.ComponentModel.DataAnnotations;
using AcxiomCRM.Common;
using AcxiomCRM.Models;
using AcxiomCRM.Validation;

namespace AcxiomCRM.ViewModels;

public class CustomerListQuery : ListQuery
{
    public CustomerStatus? Status { get; set; }
    public string? AssignedTo { get; set; }
}

public class CustomerListItem
{
    public int CustomerId { get; set; }
    public string CustomerCode { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? CompanyName { get; set; }
    public string? City { get; set; }
    public CustomerStatus Status { get; set; }
    public string AssignedToId { get; set; } = "";
    public string AssignedToName { get; set; } = "";
    public DateTime CreatedDate { get; set; }
}

public class CustomerIndexViewModel
{
    public CustomerListQuery Query { get; set; } = new();
    public PagedResult<CustomerListItem> Result { get; set; } = new();
    public List<UserOption> Users { get; set; } = new();
}

public class CustomerFormViewModel
{
    public int CustomerId { get; set; }
    public string? CustomerCode { get; set; }

    [Required(ErrorMessage = "Customer Name is required.")]
    [StringLength(100, ErrorMessage = "Customer Name cannot exceed 100 characters.")]
    [Display(Name = "Customer Name")]
    public string CustomerName { get; set; } = "";

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(150, ErrorMessage = "Email cannot exceed 150 characters.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Phone is required.")]
    [IndianPhone]
    [StringLength(10, ErrorMessage = "Enter a valid phone number.")]
    public string Phone { get; set; } = "";

    [StringLength(150, ErrorMessage = "Company Name cannot exceed 150 characters.")]
    [Display(Name = "Company Name")]
    public string? CompanyName { get; set; }

    [StringLength(250, ErrorMessage = "Address cannot exceed 250 characters.")]
    public string? Address { get; set; }

    [StringLength(60, ErrorMessage = "City cannot exceed 60 characters.")]
    public string? City { get; set; }

    [StringLength(60, ErrorMessage = "State cannot exceed 60 characters.")]
    public string? State { get; set; }

    [Required(ErrorMessage = "Status is required.")]
    public CustomerStatus Status { get; set; } = CustomerStatus.Active;

    [Display(Name = "Assigned To")]
    public string? AssignedTo { get; set; }

    [StringLength(1000, ErrorMessage = "Notes cannot exceed 1000 characters.")]
    public string? Notes { get; set; }

    /// <summary>Dropdown options (not posted).</summary>
    public List<UserOption> AssignableUsers { get; set; } = new();

    public static CustomerFormViewModel From(Customer c) => new()
    {
        CustomerId = c.CustomerId, CustomerCode = c.CustomerCode, CustomerName = c.CustomerName, Email = c.Email,
        Phone = c.Phone, CompanyName = c.CompanyName, Address = c.Address, City = c.City, State = c.State,
        Status = c.Status, AssignedTo = c.AssignedTo, Notes = c.Notes
    };
}

public class CustomerDetailsViewModel
{
    public Customer Customer { get; set; } = null!;
    public List<Opportunity> Opportunities { get; set; } = new();
    public List<FollowUp> FollowUps { get; set; } = new();
    public List<Activity> Activities { get; set; } = new();
    /// <summary>Null when the viewer may not see audit history (SalesExecutive).</summary>
    public List<AuditLog>? History { get; set; }
}
