using System.ComponentModel.DataAnnotations;

namespace AcxiomCRM.Models;

/// <summary>Append-only audit trail. No update or delete path exists.</summary>
public class AuditLog
{
    public long AuditLogId { get; set; }
    public string? UserId { get; set; }
    [MaxLength(256)] public string? UserName { get; set; }
    [Required, MaxLength(50)] public string Action { get; set; } = string.Empty;
    [Required, MaxLength(50)] public string EntityName { get; set; } = string.Empty;
    [MaxLength(50)] public string? RecordId { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    [Required, MaxLength(20)] public string Result { get; set; } = "Success";
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    [MaxLength(45)] public string? IpAddress { get; set; }
}

public static class AuditActions
{
    public const string Login = "Login", LoginFailed = "LoginFailed", Lockout = "Lockout", Logout = "Logout",
        Register = "Register", Create = "Create", Update = "Update", Delete = "Delete", StatusChange = "StatusChange",
        Convert = "Convert", Complete = "Complete", Reschedule = "Reschedule", RoleChange = "RoleChange",
        UserActivated = "UserActivated", UserDeactivated = "UserDeactivated", PasswordReset = "PasswordReset",
        Unlock = "Unlock";

    public static readonly string[] All = { Login, LoginFailed, Lockout, Logout, Register, Create, Update, Delete,
        StatusChange, Convert, Complete, Reschedule, RoleChange, UserActivated, UserDeactivated, PasswordReset, Unlock };

    public static readonly string[] Entities = { "Customer", "Lead", "Opportunity", "FollowUp", "Activity", "User", "Auth" };
}
