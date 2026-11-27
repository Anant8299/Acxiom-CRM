using AcxiomCRM.Common;
using AcxiomCRM.Data;
using AcxiomCRM.Models;
using AcxiomCRM.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace AcxiomCRM.Services;

public class ActivityService
{
    public const string Entity = "Activity";
    public const string NoRelatedError = "Select a related customer or lead.";

    private readonly ApplicationDbContext _db;
    private readonly ScopeService _scope;
    private readonly AuditService _audit;
    private readonly FollowUpService _followUps;

    public ActivityService(ApplicationDbContext db, ScopeService scope, AuditService audit, FollowUpService followUps)
    {
        _db = db;
        _scope = scope;
        _audit = audit;
        _followUps = followUps;
    }

    public async Task<PagedResult<ActivityListItem>> GetListAsync(ActivityListQuery q)
    {
        var query = await _scope.ApplyAsync(_db.Activities.AsNoTracking());

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim().ToLower();
            query = query.Where(a => a.Subject.ToLower().Contains(s));
        }
        if (q.Type.HasValue) query = query.Where(a => a.ActivityType == q.Type);
        if (q.Status.HasValue) query = query.Where(a => a.Status == q.Status);
        if (q.From.HasValue) { var from = q.From.Value.Date; query = query.Where(a => a.ActivityDate >= from); }
        if (q.To.HasValue) { var to = q.To.Value.Date.AddDays(1); query = query.Where(a => a.ActivityDate < to); }
        if (!string.IsNullOrEmpty(q.AssignedTo)) query = query.Where(a => a.AssignedTo == q.AssignedTo);

        query = (q.SortBy?.ToLower()) switch
        {
            "subject" => q.Desc ? query.OrderByDescending(a => a.Subject) : query.OrderBy(a => a.Subject),
            "type" => q.Desc ? query.OrderByDescending(a => a.ActivityType) : query.OrderBy(a => a.ActivityType),
            "status" => q.Desc ? query.OrderByDescending(a => a.Status) : query.OrderBy(a => a.Status),
            "assigned" => q.Desc ? query.OrderByDescending(a => a.AssignedUser!.FullName) : query.OrderBy(a => a.AssignedUser!.FullName),
            "date" => q.Desc ? query.OrderByDescending(a => a.ActivityDate) : query.OrderBy(a => a.ActivityDate),
            _ => query.OrderByDescending(a => a.ActivityDate)
        };

        return await query.Select(a => new ActivityListItem
        {
            ActivityId = a.ActivityId, ActivityType = a.ActivityType, Subject = a.Subject, ActivityDate = a.ActivityDate,
            Status = a.Status, CustomerId = a.CustomerId, CustomerName = a.Customer != null ? a.Customer.CustomerName : null,
            LeadId = a.LeadId, LeadName = a.Lead != null ? a.Lead.LeadName : null,
            AssignedToName = a.AssignedUser != null ? a.AssignedUser.FullName : ""
        }).ToPagedResultAsync(q.Page, q.PageSize);
    }

    public async Task<ServiceResult<Activity>> GetAsync(int id)
    {
        var a = await _db.Activities.Include(x => x.AssignedUser).Include(x => x.Customer).Include(x => x.Lead)
            .FirstOrDefaultAsync(x => x.ActivityId == id);
        if (a == null) return ServiceResult<Activity>.NotFound();
        if (!await _scope.CanAccessOwnerAsync(a.AssignedTo)) return ServiceResult<Activity>.Forbidden();
        return ServiceResult<Activity>.Ok(a);
    }

    public Task<List<UserOption>> GetLeadOptionsAsync() => _followUps.GetLeadOptionsAsync();

    public async Task<ServiceResult<Activity>> CreateAsync(ActivityFormViewModel vm)
    {
        var (errors, owner, forbidden) = await ValidateAsync(vm);
        if (forbidden) return ServiceResult<Activity>.Forbidden();
        if (errors.Count > 0) return ServiceResult<Activity>.Invalid(errors);

        var a = new Activity { AssignedTo = owner!, CreatedBy = _scope.CurrentUserId, CreatedDate = DateTime.Now };
        Apply(a, vm);
        _db.Activities.Add(a);
        await _db.SaveChangesAsync();
        var created = (await GetAsync(a.ActivityId)).Value ?? a;
        await _audit.LogAsync(AuditActions.Create, Entity, a.ActivityId.ToString(), newValue: Snapshot(created));
        return ServiceResult<Activity>.Ok(created);
    }

    public async Task<ServiceResult<Activity>> UpdateAsync(int id, ActivityFormViewModel vm)
    {
        var r = await GetAsync(id);
        if (!r.Succeeded) return r;
        var a = r.Value!;

        var (errors, owner, forbidden) = await ValidateAsync(vm);
        if (forbidden) return ServiceResult<Activity>.Forbidden();
        if (errors.Count > 0) return ServiceResult<Activity>.Invalid(errors);

        var old = Snapshot(a);
        Apply(a, vm);
        a.AssignedTo = owner!;
        await _db.SaveChangesAsync();
        var updated = (await GetAsync(id)).Value ?? a;
        await _audit.LogAsync(AuditActions.Update, Entity, id.ToString(), old, Snapshot(updated));
        return ServiceResult<Activity>.Ok(updated);
    }

    public async Task<ServiceResult<Activity>> DeleteAsync(int id)
    {
        var r = await GetAsync(id);
        if (!r.Succeeded) return r;
        var a = r.Value!;
        var old = Snapshot(a);
        _db.Activities.Remove(a);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(AuditActions.Delete, Entity, id.ToString(), old);
        return ServiceResult<Activity>.Ok(a);
    }

    private async Task<(Dictionary<string, string> errors, string? owner, bool forbidden)> ValidateAsync(ActivityFormViewModel vm)
    {
        var errors = new Dictionary<string, string>();
        if (!vm.CustomerId.HasValue && !vm.LeadId.HasValue) errors[string.Empty] = NoRelatedError;
        if (string.IsNullOrWhiteSpace(vm.Subject)) errors[nameof(vm.Subject)] = "Subject is required.";
        else if (vm.Subject.Trim().Length > 150) errors[nameof(vm.Subject)] = "Subject cannot exceed 150 characters.";
        if (vm.Description?.Length > 1000) errors[nameof(vm.Description)] = "Description cannot exceed 1000 characters.";
        if (!vm.ActivityDate.HasValue) errors[nameof(vm.ActivityDate)] = "Activity date is required.";
        if (!Enum.IsDefined(vm.ActivityType)) errors[nameof(vm.ActivityType)] = "Invalid activity type.";
        if (!Enum.IsDefined(vm.Status)) errors[nameof(vm.Status)] = "Invalid status.";

        var (forbidden, relErrors) = await _followUps.ValidateRelatedAsync(vm.CustomerId, vm.LeadId, null);
        if (forbidden) return (errors, null, true);
        foreach (var kv in relErrors) errors[kv.Key] = kv.Value;

        var owner = await _scope.ResolveAssigneeAsync(vm.AssignedTo);
        if (owner == null) errors[nameof(vm.AssignedTo)] = "You cannot assign records to this user.";
        return (errors, owner, false);
    }

    private static void Apply(Activity a, ActivityFormViewModel vm)
    {
        a.ActivityType = vm.ActivityType;
        a.Subject = vm.Subject.Trim();
        a.Description = string.IsNullOrWhiteSpace(vm.Description) ? null : vm.Description.Trim();
        a.ActivityDate = vm.ActivityDate!.Value.Date;
        a.Status = vm.Status;
        a.CustomerId = vm.CustomerId;
        a.LeadId = vm.LeadId;
    }

    /// <summary>Audit snapshot without navigation entities.</summary>
    private static object Snapshot(Activity a) => new
    {
        a.ActivityId, ActivityType = a.ActivityType.ToString(), a.Subject, a.Description, a.ActivityDate,
        Status = a.Status.ToString(), a.CustomerId, CustomerName = a.Customer?.CustomerName, a.LeadId,
        LeadName = a.Lead?.LeadName, AssignedToId = a.AssignedTo, AssignedToName = a.AssignedUser?.FullName
    };
}
