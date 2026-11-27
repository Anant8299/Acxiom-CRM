using AcxiomCRM.Common;
using AcxiomCRM.Models;
using Microsoft.AspNetCore.Identity;

namespace AcxiomCRM.Services;

public enum LoginOutcome { Success, Invalid, LockedOut }

public record LoginResult(LoginOutcome Outcome, ApplicationUser? User = null, string? Role = null);

/// <summary>Shared by the MVC AccountController and the /api/auth endpoints so every event is audited the same way.</summary>
public class AuthService
{
    public const string InvalidMessage = "Invalid login attempt.";
    public const string LockedMessage = "Account locked due to multiple failed attempts. Try again later.";

    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly AuditService _audit;
    private readonly ICurrentUser _current;

    public AuthService(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn,
        AuditService audit, ICurrentUser current)
    {
        _users = users;
        _signIn = signIn;
        _audit = audit;
        _current = current;
    }

    public async Task<LoginResult> LoginAsync(string email, string password, bool rememberMe)
    {
        email = (email ?? string.Empty).Trim();
        var user = await _users.FindByEmailAsync(email);
        if (user == null)
        {
            await _audit.LogAsync(AuditActions.LoginFailed, "Auth", null, newValue: "Unknown email",
                result: "Failure", userIdOverride: null, userNameOverride: email);
            return new LoginResult(LoginOutcome.Invalid);
        }

        if (!user.IsActive)
        {
            await _audit.LogAsync(AuditActions.LoginFailed, "Auth", user.Id, newValue: "Inactive user",
                result: "Failure", userIdOverride: user.Id, userNameOverride: user.Email);
            return new LoginResult(LoginOutcome.Invalid);
        }

        var result = await _signIn.PasswordSignInAsync(user, password ?? string.Empty, rememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            var role = (await _users.GetRolesAsync(user)).FirstOrDefault() ?? Roles.SalesExecutive;
            await _audit.LogAsync(AuditActions.Login, "Auth", user.Id, userIdOverride: user.Id, userNameOverride: user.Email);
            return new LoginResult(LoginOutcome.Success, user, role);
        }

        if (result.IsLockedOut)
        {
            await _audit.LogAsync(AuditActions.Lockout, "Auth", user.Id, newValue: "Account locked",
                result: "Failure", userIdOverride: user.Id, userNameOverride: user.Email);
            return new LoginResult(LoginOutcome.LockedOut, user);
        }

        await _audit.LogAsync(AuditActions.LoginFailed, "Auth", user.Id, newValue: "Wrong password",
            result: "Failure", userIdOverride: user.Id, userNameOverride: user.Email);
        return new LoginResult(LoginOutcome.Invalid);
    }

    public async Task<(IdentityResult Result, ApplicationUser? User)> RegisterAsync(string fullName, string email, string password)
    {
        var user = new ApplicationUser
        {
            FullName = fullName.Trim(),
            Email = email.Trim(),
            UserName = email.Trim(),
            IsActive = true,
            CreatedDate = DateTime.UtcNow
        };
        var result = await _users.CreateAsync(user, password);
        if (!result.Succeeded) return (result, null);

        await _users.AddToRoleAsync(user, Roles.SalesExecutive);
        await _audit.LogAsync(AuditActions.Register, "User", user.Id,
            newValue: new { user.FullName, user.Email, Role = Roles.SalesExecutive },
            userIdOverride: user.Id, userNameOverride: user.Email);
        await _signIn.SignInAsync(user, isPersistent: false);
        return (result, user);
    }

    public async Task LogoutAsync()
    {
        if (_current.UserId != null)
            await _audit.LogAsync(AuditActions.Logout, "Auth", _current.UserId);
        await _signIn.SignOutAsync();
    }
}
