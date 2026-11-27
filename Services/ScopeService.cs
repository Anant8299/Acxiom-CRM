using AcxiomCRM.Common;
using AcxiomCRM.Data;
using AcxiomCRM.Models;
using Microsoft.EntityFrameworkCore;

namespace AcxiomCRM.Services;

/// <summary>Record-level authorization: decides whose records the current user may see and assign.</summary>
public class ScopeService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUser _user;
    private List<string>? _visible;
    private bool _loaded;

    public ScopeService(ApplicationDbContext db, ICurrentUser user)
    {
        _db = db;
        _user = user;
    }

    private string? _role;

    public string CurrentUserId => _user.UserId ?? string.Empty;

    /// <summary>
    /// The current user's role read from the database (not the cookie), so a role or team change
    /// takes effect on the very next request.
    /// </summary>
    public async Task<string> GetRoleAsync()
    {
        if (_role != null) return _role;
        var me = _user.UserId ?? string.Empty;
        var roles = await _db.UserRoles.Where(ur => ur.UserId == me)
            .Join(_db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name!).ToListAsync();
        _role = roles.Contains(Roles.Admin) ? Roles.Admin
            : roles.Contains(Roles.Manager) ? Roles.Manager
            : Roles.SalesExecutive;
        return _role;
    }

    public async Task<bool> IsAdminAsync() => await GetRoleAsync() == Roles.Admin;
    public async Task<bool> IsManagerAsync() => await GetRoleAsync() == Roles.Manager;

    /// <summary>null = no restriction (Admin). Manager = self + team. SalesExecutive = self.</summary>
    public async Task<List<string>?> GetVisibleUserIdsAsync()
    {
        if (_loaded) return _visible;
        _loaded = true;
        var me = _user.UserId ?? string.Empty;
        var role = await GetRoleAsync();
        if (role == Roles.Admin)
            _visible = null;
        else if (role == Roles.Manager)
        {
            var team = await _db.Users.Where(u => u.ManagerId == me).Select(u => u.Id).ToListAsync();
            _visible = new List<string> { me };
            _visible.AddRange(team);
        }
        else
            _visible = new List<string> { me };
        return _visible;
    }

    public async Task<bool> CanAccessOwnerAsync(string? assignedTo)
    {
        if (string.IsNullOrEmpty(assignedTo)) return false;
        var ids = await GetVisibleUserIdsAsync();
        return ids == null || ids.Contains(assignedTo);
    }

    /// <summary>Filter any assignable query to the current user's scope.</summary>
    public async Task<IQueryable<T>> ApplyAsync<T>(IQueryable<T> query) where T : class, IAssignable
    {
        var ids = await GetVisibleUserIdsAsync();
        return ids == null ? query : query.Where(x => ids.Contains(x.AssignedTo));
    }

    /// <summary>Admin: all active users. Manager: self + active team. SalesExecutive: self.</summary>
    public async Task<List<UserOption>> GetAssignableUsersAsync()
    {
        var me = _user.UserId ?? string.Empty;
        var role = await GetRoleAsync();
        IQueryable<ApplicationUser> q = _db.Users.Where(u => u.IsActive);
        if (role == Roles.Admin) { }
        else if (role == Roles.Manager) q = q.Where(u => u.Id == me || u.ManagerId == me);
        else q = q.Where(u => u.Id == me);
        return await q.OrderBy(u => u.FullName).Select(u => new UserOption(u.Id, u.FullName)).ToListAsync();
    }

    /// <summary>
    /// Resolve the owner for a create/update. SalesExecutive is always forced to self.
    /// Returns null when the requested user is not assignable by the current user.
    /// </summary>
    public async Task<string?> ResolveAssigneeAsync(string? requested)
    {
        var me = _user.UserId ?? string.Empty;
        if (await GetRoleAsync() == Roles.SalesExecutive || string.IsNullOrWhiteSpace(requested)) return me;
        var allowed = await GetAssignableUsersAsync();
        return allowed.Any(a => a.Id == requested) ? requested : null;
    }

    /// <summary>Users visible to the current user (for filters / user lists).</summary>
    public async Task<List<UserOption>> GetVisibleUsersAsync()
    {
        var ids = await GetVisibleUserIdsAsync();
        var q = _db.Users.AsQueryable();
        if (ids != null) q = q.Where(u => ids.Contains(u.Id));
        return await q.OrderBy(u => u.FullName).Select(u => new UserOption(u.Id, u.FullName)).ToListAsync();
    }
}
