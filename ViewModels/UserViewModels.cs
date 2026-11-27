using System.ComponentModel.DataAnnotations;
using AcxiomCRM.Common;
using AcxiomCRM.Models;

namespace AcxiomCRM.ViewModels;

public static class UserStatuses
{
    public const string Active = "Active", Inactive = "Inactive", Locked = "Locked";
    public static readonly string[] All = { Active, Inactive, Locked };
}

public class UserListQuery : ListQuery
{
    public string? Role { get; set; }
    public string? Status { get; set; }
}

public class UserListItem
{
    public string Id { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Role { get; set; } = "";
    public string? ManagerId { get; set; }
    public string? ManagerName { get; set; }
    public bool IsActive { get; set; }
    public bool IsLocked { get; set; }
    public DateTimeOffset? LockoutEnd { get; set; }
    public int AccessFailedCount { get; set; }
    public DateTime CreatedDate { get; set; }
    public string Status => IsLocked ? UserStatuses.Locked : IsActive ? UserStatuses.Active : UserStatuses.Inactive;
}

public class UserIndexViewModel
{
    public UserListQuery Query { get; set; } = new();
    public PagedResult<UserListItem> Result { get; set; } = new();
    public bool CanManage { get; set; }
    public string CurrentUserId { get; set; } = "";
}

public class UserCreateViewModel
{
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(150, ErrorMessage = "Email cannot exceed 150 characters.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Full Name is required.")]
    [StringLength(100, ErrorMessage = "Full Name cannot exceed 100 characters.")]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Role is required.")]
    public string Role { get; set; } = Roles.SalesExecutive;

    [Display(Name = "Manager")]
    public string? ManagerId { get; set; }

    [Required(ErrorMessage = "Password is required.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be between 8 and 100 characters.")]
    [DataType(DataType.Password)]
    [Display(Name = "Initial Password")]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Confirm the password.")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm Password")]
    public string ConfirmPassword { get; set; } = "";

    public List<UserOption> Managers { get; set; } = new();
}

public class UserEditViewModel
{
    public string Id { get; set; } = "";
    public string? Email { get; set; }
    public bool IsSelf { get; set; }

    [Required(ErrorMessage = "Full Name is required.")]
    [StringLength(100, ErrorMessage = "Full Name cannot exceed 100 characters.")]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Role is required.")]
    public string Role { get; set; } = Roles.SalesExecutive;

    [Display(Name = "Manager")]
    public string? ManagerId { get; set; }

    public List<UserOption> Managers { get; set; } = new();
}

public class ResetPasswordViewModel
{
    [Required(ErrorMessage = "New Password is required.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be between 8 and 100 characters.")]
    [DataType(DataType.Password)]
    [Display(Name = "New Password")]
    public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "Confirm the password.")]
    [DataType(DataType.Password)]
    [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm Password")]
    public string ConfirmPassword { get; set; } = "";
}

public class UserDetailsViewModel
{
    public UserListItem User { get; set; } = new();
    public bool CanManage { get; set; }
    public bool IsSelf { get; set; }
    public List<UserListItem> TeamMembers { get; set; } = new();
    public List<AuditLog>? History { get; set; }
    public ResetPasswordViewModel Reset { get; set; } = new();
}

public class RoleSummary
{
    public string Name { get; set; } = "";
    public int UserCount { get; set; }
    public int ActiveCount { get; set; }
}
