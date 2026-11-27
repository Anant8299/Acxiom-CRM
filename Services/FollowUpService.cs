using AcxiomCRM.Common;
using AcxiomCRM.Data;
using AcxiomCRM.DTOs;
using AcxiomCRM.Models;
using AcxiomCRM.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace AcxiomCRM.Services;

public class FollowUpService
{
    public const string Entity = "FollowUp";
    public const string PastDateError = "Follow-up date cannot be earlier than today.";
    public const string NoRelatedError = "Select a related customer, lead or opportunity.";

    private readonly ApplicationDbContext _db;
    private readonly ScopeService _scope;
    private readonly AuditService _audit;

    public FollowUpService(ApplicationDbContext db, ScopeService scope, AuditService audit)
    {
        _db = db;
        _scope = scope;
        _audit = audit;
    }

    public async Task<PagedResult<FollowUpDto>> GetListAsync(FollowUpListQuery q)
    {
        var today = DateHelper.Today;
        var query = await _scope.ApplyAsync(_db.FollowUps.AsNoTracking());

        switch (q.Tab?.ToLower())
        {
            case "pending": query = query.Where(f => f.Status == FollowUpStatus.Planned); break;
            case "overdue": query = query.Where(f => f.Status == FollowUpStatus.Planned && f.FollowUpDate < today); break;
            case "completed": query = query.Where(f => f.Status == FollowUpStatus.Completed); break;
        }
        if (q.Overdue) query = query.Where(f => f.Status == FollowUpStatus.Planned && f.FollowUpDate < today);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim().ToLower();
            query = query.Where(f => f.Subject.ToLower().Contains(s));
        }
        if (q.From.HasValue) { var from = q.From.Value.Date; query = query.Where(f => f.FollowUpDate >= from); }
        if (q.To.HasValue) { var to = q.To.Value.Date.AddDays(1); query = query.Where(f => f.FollowUpDate < to); }
        if (q.Status.HasValue) query = query.Where(f => f.Status == q.Status);
        if (!string.IsNullOrEmpty(q.AssignedTo)) query = query.Where(f => f.AssignedTo == q.AssignedTo);
        if (q.CustomerId.HasValue) query = query.Where(f => f.CustomerId == q.CustomerId);
        if (q.LeadId.HasValue) query = query.Where(f => f.LeadId == q.LeadId);

        query = (q.SortBy?.ToLower()) switch
        {
            "subject" => q.Desc ? query.OrderByDescending(f => f.Subject) : query.OrderBy(f => f.Subject),
            "type" => q.Desc ? query.OrderByDescending(f => f.FollowUpType) : query.OrderBy(f => f.FollowUpType),
            "status" => q.Desc ? query.OrderByDescending(f => f.Status) : query.OrderBy(f => f.Status),
            "assigned" => q.Desc ? query.OrderByDescending(f => f.AssignedUser!.FullName) : query.OrderBy(f => f.AssignedUser!.FullName),
            "date" => q.Desc ? query.OrderByDescending(f => f.FollowUpDate) : query.OrderBy(f => f.FollowUpDate),
            _ => query.OrderBy(f => f.FollowUpDate)
        };

        return await query.Select(f => new FollowUpDto(
            f.FollowUpId, f.Subject, f.FollowUpType, f.FollowUpDate, f.Status,
            f.Status == FollowUpStatus.Planned && f.FollowUpDate < today,
            f.CustomerId, f.Customer != null ? f.Customer.CustomerName : null,
            f.LeadId, f.Lead != null ? f.Lead.LeadName : null,
            f.OpportunityId, f.Opportunity != null ? f.Opportunity.OpportunityName : null,
            f.AssignedTo, f.AssignedUser != null ? f.AssignedUser.FullName : null, f.Remarks, f.CompletedDate))
            .ToPagedResultAsync(q.Page, q.PageSize);
    }

    public async Task<ServiceResult<FollowUp>> GetAsync(int id)
    {
        var f = await _db.FollowUps.Include(x => x.AssignedUser).Include(x => x.Customer).Include(x => x.Lead)
            .Include(x => x.Opportunity).FirstOrDefaultAsync(x => x.FollowUpId == id);
        if (f == null) return ServiceResult<FollowUp>.NotFound();
        if (!await _scope.CanAccessOwnerAsync(f.AssignedTo)) return ServiceResult<FollowUp>.Forbidden();
        return ServiceResult<FollowUp>.Ok(f);
    }

    /// <summary>In-scope leads for dropdowns.</summary>
    public async Task<List<UserOption>> GetLeadOptionsAsync()
    {
        var q = await _scope.ApplyAsync(_db.Leads.AsNoTracking());
        return await q.OrderBy(l => l.LeadName)
            .Select(l => new UserOption(l.LeadId.ToString(), l.LeadName + (l.CompanyName != null ? " (" + l.CompanyName + ")" : "")))
            .ToListAsync();
    }

    /// <summary>In-scope opportunities for dropdowns.</summary>
    public async Task<List<UserOption>> GetOpportunityOptionsAsync()
    {
        var q = await _scope.ApplyAsync(_db.Opportunities.AsNoTracking());
        return await q.OrderBy(o => o.OpportunityName)
            .Select(o => new UserOption(o.OpportunityId.ToString(), o.OpportunityName)).ToListAsync();
    }

    /// <summary>
    /// Checks that each given related record exists and is in the caller's scope.
    /// forbidden = true when a record is outside scope; otherwise field errors (empty when valid).
    /// </summary>
    public async Task<(bool forbidden, Dictionary<string, string> errors)> ValidateRelatedAsync(int? customerId, int? leadId, int? opportunityId)
    {
        var errors = new Dictionary<string, string>();
        if (customerId.HasValue)
        {
            var owner = await _db.Customers.Where(c => c.CustomerId == customerId).Select(c => c.AssignedTo).FirstOrDefaultAsync();
            if (owner == null) errors["CustomerId"] = "Selected customer does not exist.";
            else if (!await _scope.CanAccessOwnerAsync(owner)) return (true, errors);
        }
        if (leadId.HasValue)
        {
            var owner = await _db.Leads.Where(l => l.LeadId == leadId).Select(l => l.AssignedTo).FirstOrDefaultAsync();
            if (owner == null) errors["LeadId"] = "Selected lead does not exist.";
            else if (!await _scope.CanAccessOwnerAsync(owner)) return (true, errors);
        }
        if (opportunityId.HasValue)
        {
            var owner = await _db.Opportunities.Where(o => o.OpportunityId == opportunityId).Select(o => o.AssignedTo).FirstOrDefaultAsync();
            if (owner == null) errors["OpportunityId"] = "Selected opportunity does not exist.";
            else if (!await _scope.CanAccessOwnerAsync(owner)) return (true, errors);
        }
        return (false, errors);
    }

    public async Task<ServiceResult<FollowUp>> CreateAsync(FollowUpFormViewModel vm)
    {
        var errors = BasicErrors(vm);
        if (vm.FollowUpDate.HasValue && vm.FollowUpDate.Value.Date < DateHelper.Today)
            errors[nameof(vm.FollowUpDate)] = PastDateError;

        var (forbidden, relErrors) = await ValidateRelatedAsync(vm.CustomerId, vm.LeadId, vm.OpportunityId);
        if (forbidden) return ServiceResult<FollowUp>.Forbidden();
        foreach (var kv in relErrors) errors[kv.Key] = kv.Value;

        var owner = await _scope.ResolveAssigneeAsync(vm.AssignedTo);
        if (owner == null) errors[nameof(vm.AssignedTo)] = "You cannot assign records to this user.";
        if (errors.Count > 0) return ServiceResult<FollowUp>.Invalid(errors);

        var f = new FollowUp
        {
            Status = FollowUpStatus.Planned,
            AssignedTo = owner!,
            CreatedBy = _scope.CurrentUserId,
            CreatedDate = DateTime.Now
        };
        Apply(f, vm);
        _db.FollowUps.Add(f);
        await _db.SaveChangesAsync();
        var created = (await GetAsync(f.FollowUpId)).Value ?? f;
        await _audit.LogAsync(AuditActions.Create, Entity, f.FollowUpId.ToString(), newValue: FollowUpDto.From(created));
        return ServiceResult<FollowUp>.Ok(created);
    }

    public async Task<ServiceResult<FollowUp>> UpdateAsync(int id, FollowUpFormViewModel vm)
    {
        var r = await GetAsync(id);
        if (!r.Succeeded) return r;
        var f = r.Value!;

        var errors = BasicErrors(vm);
        // Moving the date of a planned follow-up is a reschedule and must not land in the past.
        var rescheduled = f.Status == FollowUpStatus.Planned && vm.FollowUpDate.HasValue
                          && vm.FollowUpDate.Value.Date != f.FollowUpDate.Date;
        if (rescheduled && vm.FollowUpDate!.Value.Date < DateHelper.Today)
            errors[nameof(vm.FollowUpDate)] = PastDateError;

        var (forbidden, relErrors) = await ValidateRelatedAsync(vm.CustomerId, vm.LeadId, vm.OpportunityId);
        if (forbidden) return ServiceResult<FollowUp>.Forbidden();
        foreach (var kv in relErrors) errors[kv.Key] = kv.Value;

        var owner = await _scope.ResolveAssigneeAsync(vm.AssignedTo);
        if (owner == null) errors[nameof(vm.AssignedTo)] = "You cannot assign records to this user.";
        if (errors.Count > 0) return ServiceResult<FollowUp>.Invalid(errors);

        var old = FollowUpDto.From(f);
        Apply(f, vm);
        f.AssignedTo = owner!;
        await _db.SaveChangesAsync();
        var updated = (await GetAsync(id)).Value ?? f;
        await _audit.LogAsync(rescheduled ? AuditActions.Reschedule : AuditActions.Update, Entity, id.ToString(),
            old, FollowUpDto.From(updated));
        return ServiceResult<FollowUp>.Ok(updated);
    }

    /// <summary>Completed, Missed or Cancelled. Only planned follow-ups can change status.</summary>
    public async Task<ServiceResult<FollowUp>> ChangeStatusAsync(int id, FollowUpStatus status)
    {
        var r = await GetAsync(id);
        if (!r.Succeeded) return r;
        var f = r.Value!;
        if (status == FollowUpStatus.Planned || !Enum.IsDefined(status))
            return ServiceResult<FollowUp>.Invalid("Status", "Invalid status.");
        if (f.Status != FollowUpStatus.Planned)
            return ServiceResult<FollowUp>.Conflict("Status", $"Only planned follow-ups can be changed. This one is {f.Status}.");

        var old = FollowUpDto.From(f);
        f.Status = status;
        if (status == FollowUpStatus.Completed) f.CompletedDate = DateTime.Now;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(status == FollowUpStatus.Completed ? AuditActions.Complete : AuditActions.StatusChange,
            Entity, id.ToString(), old, FollowUpDto.From(f));
        return ServiceResult<FollowUp>.Ok(f);
    }

    private static Dictionary<string, string> BasicErrors(FollowUpFormViewModel vm)
    {
        var errors = new Dictionary<string, string>();
        if (!vm.CustomerId.HasValue && !vm.LeadId.HasValue && !vm.OpportunityId.HasValue)
            errors[string.Empty] = NoRelatedError;
        if (!vm.FollowUpDate.HasValue) errors[nameof(vm.FollowUpDate)] = "Follow-up date is required.";
        if (string.IsNullOrWhiteSpace(vm.Subject)) errors[nameof(vm.Subject)] = "Subject is required.";
        else if (vm.Subject.Trim().Length > 150) errors[nameof(vm.Subject)] = "Subject cannot exceed 150 characters.";
        if (vm.Remarks?.Length > 1000) errors[nameof(vm.Remarks)] = "Remarks cannot exceed 1000 characters.";
        if (!Enum.IsDefined(vm.FollowUpType)) errors[nameof(vm.FollowUpType)] = "Invalid follow-up type.";
        return errors;
    }

    private static void Apply(FollowUp f, FollowUpFormViewModel vm)
    {
        f.CustomerId = vm.CustomerId;
        f.LeadId = vm.LeadId;
        f.OpportunityId = vm.OpportunityId;
        f.FollowUpDate = vm.FollowUpDate!.Value.Date;
        f.Subject = vm.Subject.Trim();
        f.FollowUpType = vm.FollowUpType;
        f.Remarks = string.IsNullOrWhiteSpace(vm.Remarks) ? null : vm.Remarks.Trim();
    }
}
