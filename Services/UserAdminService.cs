using AcxiomCRM.Common;
using AcxiomCRM.Data;
using AcxiomCRM.Models;
using AcxiomCRM.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AcxiomCRM.Services;

/// <summary>User administration (Admin), team user listing (Manager) and audit log queries (Admin).</summary>
public class UserAdminService
{
    public const string Entity = "User";

    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly ICurrentUser _me;
    private readonly AuditService _audit;

    public UserAdminService(ApplicationDbContext db, UserManager<ApplicationUser> users, ICurrentUser me, AuditService audit)
    {
        _db = db;
        _users = users;
        _me = me;
        _audit = audit;
    }

    private string MyId => _me.UserId ?? string.Empty;

    // ---------- Queries ----------

    /// <summary>All users visible to the caller (Admin: all, Manager: self + team) as list items. Users table is small.</summary>
    private async Task<List<UserListItem>> LoadVisibleAsync()
    {
        IQueryable<ApplicationUser> q = _db.Users.AsNoTracking();
        if (!_me.IsAdmin)
        {
            var me = MyId;
            q = q.Where(u => u.Id == me || u.ManagerId == me);
        }

        var roles = await _db.UserRoles.Join(_db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name })
            .ToListAsync();
        var roleMap = roles.GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => g.First().Name ?? "");

        var rows = await q.Select(u => new
        {
            u.Id, u.FullName, u.Email, u.ManagerId, ManagerName = u.Manager != null ? u.Manager.FullName : null,
            u.IsActive, u.LockoutEnd, u.AccessFailedCount, u.CreatedDate
        }).ToListAsync();

        var now = DateTimeOffset.UtcNow;
        return rows.Select(u => new UserListItem
        {
            Id = u.Id, FullName = u.FullName, Email = u.Email ?? "", ManagerId = u.ManagerId, ManagerName = u.ManagerName,
            IsActive = u.IsActive, LockoutEnd = u.LockoutEnd, IsLocked = u.LockoutEnd.HasValue && u.LockoutEnd.Value > now,
            AccessFailedCount = u.AccessFailedCount, CreatedDate = u.CreatedDate,
            Role = roleMap.TryGetValue(u.Id, out var r) ? r : ""
        }).ToList();
    }

    public async Task<PagedResult<UserListItem>> GetListAsync(UserListQuery q)
    {
        IEnumerable<UserListItem> items = await LoadVisibleAsync();

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            items = items.Where(u => u.FullName.Contains(s, StringComparison.OrdinalIgnoreCase)
                                     || u.Email.Contains(s, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrEmpty(q.Role)) items = items.Where(u => u.Role == q.Role);
        if (!string.IsNullOrEmpty(q.Status)) items = items.Where(u => u.Status == q.Status);

        items = (q.SortBy?.ToLower()) switch
        {
            "email" => q.Desc ? items.OrderByDescending(u => u.Email) : items.OrderBy(u => u.Email),
            "role" => q.Desc ? items.OrderByDescending(u => u.Role) : items.OrderBy(u => u.Role),
            "manager" => q.Desc ? items.OrderByDescending(u => u.ManagerName) : items.OrderBy(u => u.ManagerName),
            "status" => q.Desc ? items.OrderByDescending(u => u.Status) : items.OrderBy(u => u.Status),
            "created" => q.Desc ? items.OrderByDescending(u => u.CreatedDate) : items.OrderBy(u => u.CreatedDate),
            "name" => q.Desc ? items.OrderByDescending(u => u.FullName) : items.OrderBy(u => u.FullName),
            _ => items.OrderBy(u => u.FullName)
        };

        return items.ToPagedResult(q.Page, q.PageSize);
    }

    public async Task<ServiceResult<UserDetailsViewModel>> GetDetailsAsync(string id)
    {
        if (!await _db.Users.AnyAsync(u => u.Id == id)) return ServiceResult<UserDetailsViewModel>.NotFound();
        var visible = await LoadVisibleAsync();
        var item = visible.FirstOrDefault(u => u.Id == id);
        if (item == null) return ServiceResult<UserDetailsViewModel>.Forbidden();

        var vm = new UserDetailsViewModel
        {
            User = item,
            CanManage = _me.IsAdmin,
            IsSelf = id == MyId,
            TeamMembers = visible.Where(u => u.ManagerId == id).OrderBy(u => u.FullName).ToList(),
            History = await _audit.GetHistoryAsync(Entity, id)
        };
        return ServiceResult<UserDetailsViewModel>.Ok(vm);
    }

    public async Task<ServiceResult<UserEditViewModel>> GetEditAsync(string id)
    {
        var user = await _users.FindByIdAsync(id);
        if (user == null) return ServiceResult<UserEditViewModel>.NotFound();
        return ServiceResult<UserEditViewModel>.Ok(new UserEditViewModel
        {
            Id = user.Id, Email = user.Email, FullName = user.FullName, ManagerId = user.ManagerId,
            Role = await GetRoleAsync(user), IsSelf = user.Id == MyId
        });
    }

    public async Task<List<UserOption>> GetManagerOptionsAsync()
    {
        var managers = await _users.GetUsersInRoleAsync(Roles.Manager);
        return managers.OrderBy(m => m.FullName).Select(m => new UserOption(m.Id, m.FullName)).ToList();
    }

    public async Task<List<RoleSummary>> GetRoleSummariesAsync()
    {
        var rows = await _db.UserRoles.Join(_db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { r.Name, ur.UserId })
            .Join(_db.Users, x => x.UserId, u => u.Id, (x, u) => new { x.Name, u.IsActive })
            .ToListAsync();
        return Roles.AllRoles.Select(r => new RoleSummary
        {
            Name = r,
            UserCount = rows.Count(x => x.Name == r),
            ActiveCount = rows.Count(x => x.Name == r && x.IsActive)
        }).ToList();
    }

    // ---------- Commands (Admin) ----------

    public async Task<ServiceResult<ApplicationUser>> CreateAsync(UserCreateViewModel vm)
    {
        var errors = await ValidateRoleAndManagerAsync(vm.Role, vm.ManagerId, null);
        var email = (vm.Email ?? "").Trim();
        if (string.IsNullOrWhiteSpace(vm.FullName)) errors[nameof(vm.FullName)] = "Full Name is required.";
        if (email.Length == 0) errors[nameof(vm.Email)] = "Email is required.";
        if (errors.Count > 0) return ServiceResult<ApplicationUser>.Invalid(errors);
        if (await _users.FindByEmailAsync(email) != null)
            return ServiceResult<ApplicationUser>.Conflict(nameof(vm.Email), "A user with this email already exists.");

        var user = new ApplicationUser
        {
            UserName = email, Email = email, EmailConfirmed = true, FullName = vm.FullName.Trim(), IsActive = true,
            ManagerId = vm.Role == Roles.SalesExecutive && !string.IsNullOrEmpty(vm.ManagerId) ? vm.ManagerId : null,
            CreatedDate = DateTime.UtcNow, LockoutEnabled = true
        };
        var created = await _users.CreateAsync(user, vm.Password);
        if (!created.Succeeded) return IdentityFailure<ApplicationUser>(created, nameof(vm.Password));

        var roleResult = await _users.AddToRoleAsync(user, vm.Role);
        if (!roleResult.Succeeded) return IdentityFailure<ApplicationUser>(roleResult, "");

        await _audit.LogAsync(AuditActions.Create, Entity, user.Id, newValue: Snapshot(user, vm.Role));
        return ServiceResult<ApplicationUser>.Ok(user);
    }

    public async Task<ServiceResult<ApplicationUser>> UpdateAsync(string id, UserEditViewModel vm)
    {
        var user = await _users.FindByIdAsync(id);
        if (user == null) return ServiceResult<ApplicationUser>.NotFound();
        var oldRole = await GetRoleAsync(user);

        var errors = await ValidateRoleAndManagerAsync(vm.Role, vm.ManagerId, id);
        if (string.IsNullOrWhiteSpace(vm.FullName)) errors[nameof(vm.FullName)] = "Full Name is required.";
        if (id == MyId && vm.Role != oldRole) errors[nameof(vm.Role)] = "You cannot change your own role.";
        if (errors.Count > 0) return ServiceResult<ApplicationUser>.Invalid(errors);

        var old = Snapshot(user, oldRole);
        user.FullName = vm.FullName.Trim();
        user.ManagerId = vm.Role == Roles.SalesExecutive && !string.IsNullOrEmpty(vm.ManagerId) ? vm.ManagerId : null;
        var updated = await _users.UpdateAsync(user);
        if (!updated.Succeeded) return IdentityFailure<ApplicationUser>(updated, "");

        var roleChanged = vm.Role != oldRole;
        if (roleChanged)
        {
            var current = await _users.GetRolesAsync(user);
            if (current.Count > 0) await _users.RemoveFromRolesAsync(user, current);
            var add = await _users.AddToRoleAsync(user, vm.Role);
            if (!add.Succeeded) return IdentityFailure<ApplicationUser>(add, "");
            // A demoted Manager's team loses its manager link.
            if (oldRole == Roles.Manager)
            {
                var team = await _db.Users.Where(u => u.ManagerId == id).ToListAsync();
                foreach (var t in team) t.ManagerId = null;
                await _db.SaveChangesAsync();
            }
            await _users.UpdateSecurityStampAsync(user);
            await _audit.LogAsync(AuditActions.RoleChange, Entity, user.Id, new { Role = oldRole }, new { Role = vm.Role });
        }

        var now = Snapshot(user, vm.Role);
        if (old.FullName != now.FullName || old.ManagerId != now.ManagerId)
            await _audit.LogAsync(AuditActions.Update, Entity, user.Id, old, now);
        return ServiceResult<ApplicationUser>.Ok(user);
    }

    public async Task<ServiceResult<ApplicationUser>> SetActiveAsync(string id, bool active)
    {
        var user = await _users.FindByIdAsync(id);
        if (user == null) return ServiceResult<ApplicationUser>.NotFound();
        if (!active && id == MyId) return ServiceResult<ApplicationUser>.Invalid("", "You cannot deactivate your own account.");
        if (user.IsActive == active) return ServiceResult<ApplicationUser>.Ok(user);

        user.IsActive = active;
        var r = await _users.UpdateAsync(user);
        if (!r.Succeeded) return IdentityFailure<ApplicationUser>(r, "");
        // New security stamp ends any existing sessions for a deactivated user.
        if (!active) await _users.UpdateSecurityStampAsync(user);

        await _audit.LogAsync(active ? AuditActions.UserActivated : AuditActions.UserDeactivated, Entity, user.Id,
            new { IsActive = !active }, new { IsActive = active });
        return ServiceResult<ApplicationUser>.Ok(user);
    }

    public async Task<ServiceResult<ApplicationUser>> UnlockAsync(string id)
    {
        var user = await _users.FindByIdAsync(id);
        if (user == null) return ServiceResult<ApplicationUser>.NotFound();
        if (!(user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow))
            return ServiceResult<ApplicationUser>.Invalid("", "This account is not locked.");

        var old = new { user.LockoutEnd, user.AccessFailedCount };
        await _users.SetLockoutEndDateAsync(user, null);
        await _users.ResetAccessFailedCountAsync(user);
        await _audit.LogAsync(AuditActions.Unlock, Entity, user.Id, old, new { LockoutEnd = (DateTimeOffset?)null, AccessFailedCount = 0 });
        return ServiceResult<ApplicationUser>.Ok(user);
    }

    public async Task<ServiceResult<ApplicationUser>> ResetPasswordAsync(string id, ResetPasswordViewModel vm)
    {
        var user = await _users.FindByIdAsync(id);
        if (user == null) return ServiceResult<ApplicationUser>.NotFound();

        var token = await _users.GeneratePasswordResetTokenAsync(user);
        var r = await _users.ResetPasswordAsync(user, token, vm.NewPassword);
        if (!r.Succeeded)
        {
            await _audit.LogAsync(AuditActions.PasswordReset, Entity, user.Id, newValue: new { PasswordChanged = false }, result: "Failure");
            return IdentityFailure<ApplicationUser>(r, "Reset." + nameof(vm.NewPassword));
        }
        await _audit.LogAsync(AuditActions.PasswordReset, Entity, user.Id, newValue: new { PasswordChanged = true });
        return ServiceResult<ApplicationUser>.Ok(user);
    }

    // ---------- Audit log queries (Admin) ----------

    public async Task<PagedResult<AuditLog>> GetAuditLogsAsync(AuditLogListQuery q)
    {
        var query = _db.AuditLogs.AsNoTracking();
        if (!string.IsNullOrEmpty(q.UserId)) query = query.Where(a => a.UserId == q.UserId);
        if (!string.IsNullOrWhiteSpace(q.UserName))
        {
            var s = q.UserName.Trim().ToLower();
            query = query.Where(a => a.UserName != null && a.UserName.ToLower().Contains(s));
        }
        if (!string.IsNullOrEmpty(q.EntityName)) query = query.Where(a => a.EntityName == q.EntityName);
        if (!string.IsNullOrEmpty(q.Action)) query = query.Where(a => a.Action == q.Action);
        if (!string.IsNullOrEmpty(q.Result)) query = query.Where(a => a.Result == q.Result);
        if (!string.IsNullOrEmpty(q.RecordId)) query = query.Where(a => a.RecordId == q.RecordId);
        if (q.From.HasValue)
        {
            var from = DateTime.SpecifyKind(q.From.Value.Date, DateTimeKind.Local).ToUniversalTime();
            query = query.Where(a => a.CreatedDate >= from);
        }
        if (q.To.HasValue)
        {
            var to = DateTime.SpecifyKind(q.To.Value.Date.AddDays(1), DateTimeKind.Local).ToUniversalTime();
            query = query.Where(a => a.CreatedDate < to);
        }

        query = (q.SortBy?.ToLower()) switch
        {
            "user" => q.Desc ? query.OrderByDescending(a => a.UserName) : query.OrderBy(a => a.UserName),
            "action" => q.Desc ? query.OrderByDescending(a => a.Action) : query.OrderBy(a => a.Action),
            "entity" => q.Desc ? query.OrderByDescending(a => a.EntityName) : query.OrderBy(a => a.EntityName),
            "date" => q.Desc ? query.OrderByDescending(a => a.AuditLogId) : query.OrderBy(a => a.AuditLogId),
            _ => query.OrderByDescending(a => a.AuditLogId)
        };
        return await query.ToPagedResultAsync(q.Page, q.PageSize);
    }

    public async Task<ServiceResult<AuditLog>> GetAuditLogAsync(long id)
    {
        var log = await _db.AuditLogs.AsNoTracking().FirstOrDefaultAsync(a => a.AuditLogId == id);
        return log == null ? ServiceResult<AuditLog>.NotFound() : ServiceResult<AuditLog>.Ok(log);
    }

    public Task<List<UserOption>> GetAllUserOptionsAsync() =>
        _db.Users.AsNoTracking().OrderBy(u => u.FullName)
            .Select(u => new UserOption(u.Id, u.FullName + " (" + u.Email + ")")).ToListAsync();

    // ---------- Helpers ----------

    private async Task<string> GetRoleAsync(ApplicationUser user) => (await _users.GetRolesAsync(user)).FirstOrDefault() ?? "";

    private async Task<Dictionary<string, string>> ValidateRoleAndManagerAsync(string? role, string? managerId, string? userId)
    {
        var errors = new Dictionary<string, string>();
        if (string.IsNullOrEmpty(role) || !Roles.AllRoles.Contains(role))
        {
            errors["Role"] = "Select a valid role.";
            return errors;
        }
        if (role == Roles.SalesExecutive && !string.IsNullOrEmpty(managerId))
        {
            if (managerId == userId) errors["ManagerId"] = "A user cannot be their own manager.";
            else if (!(await GetManagerOptionsAsync()).Any(m => m.Id == managerId))
                errors["ManagerId"] = "Selected manager is not a Manager.";
        }
        return errors;
    }

    private static UserSnapshot Snapshot(ApplicationUser u, string role) => new(u.FullName, u.Email, role, u.ManagerId, u.IsActive);

    private record UserSnapshot(string FullName, string? Email, string Role, string? ManagerId, bool IsActive);

    private static ServiceResult<T> IdentityFailure<T>(IdentityResult result, string passwordField)
    {
        var errors = new Dictionary<string, string>();
        foreach (var e in result.Errors)
        {
            var key = e.Code.StartsWith("Password", StringComparison.Ordinal) ? passwordField
                : e.Code is "DuplicateUserName" or "DuplicateEmail" or "InvalidEmail" or "InvalidUserName" ? "Email"
                : "";
            errors[key] = errors.TryGetValue(key, out var existing) ? existing + " " + e.Description : e.Description;
        }
        if (errors.Count == 0) errors[""] = "The request could not be completed.";
        return ServiceResult<T>.Invalid(errors);
    }
}
