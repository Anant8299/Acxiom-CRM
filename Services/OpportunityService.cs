using AcxiomCRM.Common;
using AcxiomCRM.Data;
using AcxiomCRM.DTOs;
using AcxiomCRM.Models;
using AcxiomCRM.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace AcxiomCRM.Services;

public class OpportunityService
{
    public const string Entity = "Opportunity";
    public const string AmountMessage = "Opportunity Amount must be greater than 0.";
    public const string ProbabilityMessage = "Probability must be between 0 and 100.";
    public const string CloseDateMessage = "Expected Close Date cannot be in the past.";

    private readonly ApplicationDbContext _db;
    private readonly ScopeService _scope;
    private readonly AuditService _audit;
    private readonly CustomerService _customers;

    public OpportunityService(ApplicationDbContext db, ScopeService scope, AuditService audit, CustomerService customers)
    {
        _db = db;
        _scope = scope;
        _audit = audit;
        _customers = customers;
    }

    public async Task<PagedResult<OpportunityListItem>> GetListAsync(OpportunityListQuery q)
    {
        var query = await _scope.ApplyAsync(_db.Opportunities.AsNoTracking());

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim().ToLower();
            query = query.Where(o => o.OpportunityName.ToLower().Contains(s)
                                     || (o.Customer != null && o.Customer.CustomerName.ToLower().Contains(s)));
        }
        if (q.Stage.HasValue) query = query.Where(o => o.Stage == q.Stage);
        if (q.Status.HasValue) query = query.Where(o => o.Status == q.Status);
        if (!string.IsNullOrEmpty(q.AssignedTo)) query = query.Where(o => o.AssignedTo == q.AssignedTo);

        query = (q.SortBy?.ToLower()) switch
        {
            "name" => q.Desc ? query.OrderByDescending(o => o.OpportunityName) : query.OrderBy(o => o.OpportunityName),
            "customer" => q.Desc ? query.OrderByDescending(o => o.Customer!.CustomerName) : query.OrderBy(o => o.Customer!.CustomerName),
            "amount" => q.Desc ? query.OrderByDescending(o => o.Amount) : query.OrderBy(o => o.Amount),
            "stage" => q.Desc ? query.OrderByDescending(o => o.Stage) : query.OrderBy(o => o.Stage),
            "probability" => q.Desc ? query.OrderByDescending(o => o.Probability) : query.OrderBy(o => o.Probability),
            "closedate" => q.Desc ? query.OrderByDescending(o => o.ExpectedCloseDate) : query.OrderBy(o => o.ExpectedCloseDate),
            "created" => q.Desc ? query.OrderByDescending(o => o.CreatedDate) : query.OrderBy(o => o.CreatedDate),
            _ => query.OrderByDescending(o => o.CreatedDate)
        };

        return await query.Select(o => new OpportunityListItem
        {
            OpportunityId = o.OpportunityId, OpportunityName = o.OpportunityName, CustomerId = o.CustomerId,
            CustomerName = o.Customer != null ? o.Customer.CustomerName : "", LeadId = o.LeadId, Amount = o.Amount,
            Stage = o.Stage, Probability = o.Probability, ExpectedCloseDate = o.ExpectedCloseDate, Status = o.Status,
            AssignedToId = o.AssignedTo, AssignedToName = o.AssignedUser != null ? o.AssignedUser.FullName : "",
            CreatedDate = o.CreatedDate
        }).ToPagedResultAsync(q.Page, q.PageSize);
    }

    /// <summary>Load one opportunity in the user's scope (with customer, lead and owner).</summary>
    public async Task<ServiceResult<Opportunity>> GetAsync(int id)
    {
        var o = await _db.Opportunities.Include(x => x.Customer).Include(x => x.Lead).Include(x => x.AssignedUser)
            .FirstOrDefaultAsync(x => x.OpportunityId == id);
        if (o == null) return ServiceResult<Opportunity>.NotFound();
        if (!await _scope.CanAccessOwnerAsync(o.AssignedTo)) return ServiceResult<Opportunity>.Forbidden();
        return ServiceResult<Opportunity>.Ok(o);
    }

    public async Task<ServiceResult<OpportunityDetailsViewModel>> GetDetailsAsync(int id, bool includeHistory)
    {
        var r = await GetAsync(id);
        if (!r.Succeeded) return r.As<OpportunityDetailsViewModel>();
        var vm = new OpportunityDetailsViewModel
        {
            Opportunity = r.Value!,
            FollowUps = await _db.FollowUps.AsNoTracking().Include(f => f.AssignedUser)
                .Where(f => f.OpportunityId == id).OrderByDescending(f => f.FollowUpDate).ToListAsync(),
            History = includeHistory ? await _audit.GetHistoryAsync(Entity, id.ToString()) : null
        };
        return ServiceResult<OpportunityDetailsViewModel>.Ok(vm);
    }

    /// <summary>In-scope opportunities for dropdowns in other modules.</summary>
    public async Task<List<UserOption>> GetOptionsAsync()
    {
        var q = await _scope.ApplyAsync(_db.Opportunities.AsNoTracking());
        return await q.OrderBy(o => o.OpportunityName)
            .Select(o => new UserOption(o.OpportunityId.ToString(), o.OpportunityName)).ToListAsync();
    }

    /// <summary>In-scope leads for the optional lead dropdown.</summary>
    public async Task<List<UserOption>> GetLeadOptionsAsync()
    {
        var q = await _scope.ApplyAsync(_db.Leads.AsNoTracking());
        return await q.OrderBy(l => l.LeadName)
            .Select(l => new UserOption(l.LeadId.ToString(), l.LeadName + " (" + l.LeadCode + ")")).ToListAsync();
    }

    public async Task<PipelineViewModel> GetPipelineAsync()
    {
        var q = await _scope.ApplyAsync(_db.Opportunities.AsNoTracking());
        var all = await q.Include(o => o.Customer).OrderBy(o => o.ExpectedCloseDate).ToListAsync();
        var open = all.Where(o => o.IsActive).ToList();
        return new PipelineViewModel
        {
            Columns = Enum.GetValues<OpportunityStage>()
                .Select(s => new PipelineColumn { Stage = s, Items = all.Where(o => o.Stage == s).ToList() }).ToList(),
            TotalOpen = open.Sum(o => o.Amount),
            WeightedOpen = open.Sum(o => o.WeightedAmount)
        };
    }

    public async Task<ServiceResult<Opportunity>> CreateAsync(OpportunityFormViewModel vm)
    {
        Normalize(vm);
        var errors = await ValidateAsync(vm);
        var owner = await _scope.ResolveAssigneeAsync(vm.AssignedTo);
        if (owner == null) errors[nameof(vm.AssignedTo)] = "You cannot assign records to this user.";
        if (errors.Count > 0) return ServiceResult<Opportunity>.Invalid(errors);

        var o = new Opportunity
        {
            CreatedDate = DateTime.Now,
            CreatedBy = _scope.CurrentUserId,
            AssignedTo = owner!
        };
        Apply(o, vm);
        if (!o.IsActive) o.ClosedDate = DateTime.Now;
        _db.Opportunities.Add(o);
        await _db.SaveChangesAsync();
        await LoadRefsAsync(o);
        await _audit.LogAsync(AuditActions.Create, Entity, o.OpportunityId.ToString(), newValue: OpportunityDto.From(o));
        return ServiceResult<Opportunity>.Ok(o);
    }

    public async Task<ServiceResult<Opportunity>> UpdateAsync(int id, OpportunityFormViewModel vm)
    {
        var r = await GetAsync(id);
        if (!r.Succeeded) return r;
        var o = r.Value!;

        Normalize(vm);
        var errors = await ValidateAsync(vm);
        var owner = await _scope.ResolveAssigneeAsync(vm.AssignedTo);
        if (owner == null) errors[nameof(vm.AssignedTo)] = "You cannot assign records to this user.";
        if (errors.Count > 0) return ServiceResult<Opportunity>.Invalid(errors);

        var old = OpportunityDto.From(o);
        var oldStage = o.Stage;
        var oldStatus = o.Status;
        Apply(o, vm);
        o.AssignedTo = owner!;
        o.ModifiedDate = DateTime.Now;
        if (o.IsActive) o.ClosedDate = null;
        else if (oldStage != o.Stage || o.ClosedDate == null) o.ClosedDate = DateTime.Now;
        await _db.SaveChangesAsync();
        await LoadRefsAsync(o);
        await _audit.LogAsync(AuditActions.Update, Entity, o.OpportunityId.ToString(), old, OpportunityDto.From(o));
        if (oldStage != o.Stage)
            await _audit.LogAsync(AuditActions.StatusChange, Entity, o.OpportunityId.ToString(),
                new { Stage = oldStage.ToString(), Status = oldStatus.ToString() },
                new { Stage = o.Stage.ToString(), Status = o.Status.ToString() });
        return ServiceResult<Opportunity>.Ok(o);
    }

    public async Task<ServiceResult<Opportunity>> DeleteAsync(int id)
    {
        var r = await GetAsync(id);
        if (!r.Succeeded) return r;
        var o = r.Value!;
        var old = OpportunityDto.From(o);
        o.IsDeleted = true;
        o.ModifiedDate = DateTime.Now;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(AuditActions.Delete, Entity, o.OpportunityId.ToString(), old, new { IsDeleted = true });
        return ServiceResult<Opportunity>.Ok(o);
    }

    /// <summary>
    /// Business-rule check without saving, so a form with field errors can still show the
    /// amount / probability / close-date / customer messages in the same round.
    /// </summary>
    public async Task<Dictionary<string, string>> ValidateFormAsync(OpportunityFormViewModel vm)
    {
        Normalize(vm);
        var errors = await ValidateAsync(vm);
        if (await _scope.ResolveAssigneeAsync(vm.AssignedTo) == null)
            errors[nameof(vm.AssignedTo)] = "You cannot assign records to this user.";
        return errors;
    }

    /// <summary>Won/Lost stages force the probability before validation.</summary>
    private static void Normalize(OpportunityFormViewModel vm)
    {
        if (vm.Stage == OpportunityStage.Won) vm.Probability = 100;
        else if (vm.Stage == OpportunityStage.Lost) vm.Probability = 0;
    }

    private async Task<Dictionary<string, string>> ValidateAsync(OpportunityFormViewModel vm)
    {
        var errors = new Dictionary<string, string>();
        var active = vm.Stage != OpportunityStage.Won && vm.Stage != OpportunityStage.Lost;

        if (string.IsNullOrWhiteSpace(vm.OpportunityName)) errors[nameof(vm.OpportunityName)] = "Opportunity Name is required.";
        if (!Enum.IsDefined(vm.Stage)) errors[nameof(vm.Stage)] = "Invalid stage.";

        if (vm.Amount == null || vm.Amount < 0 || (active && vm.Amount <= 0))
            errors[nameof(vm.Amount)] = AmountMessage;
        if (vm.Probability == null || vm.Probability < 0 || vm.Probability > 100)
            errors[nameof(vm.Probability)] = ProbabilityMessage;
        if (vm.ExpectedCloseDate == null)
            errors[nameof(vm.ExpectedCloseDate)] = "Expected Close Date is required.";
        else if (active && vm.ExpectedCloseDate.Value.Date < DateHelper.Today)
            errors[nameof(vm.ExpectedCloseDate)] = CloseDateMessage;

        if (vm.CustomerId == null || !(await _customers.GetAsync(vm.CustomerId.Value)).Succeeded)
            errors[nameof(vm.CustomerId)] = "Select a valid customer.";

        if (vm.LeadId != null)
        {
            var lead = await _db.Leads.AsNoTracking().FirstOrDefaultAsync(l => l.LeadId == vm.LeadId);
            if (lead == null || !await _scope.CanAccessOwnerAsync(lead.AssignedTo))
                errors[nameof(vm.LeadId)] = "Select a valid lead.";
        }
        return errors;
    }

    private static void Apply(Opportunity o, OpportunityFormViewModel vm)
    {
        o.OpportunityName = vm.OpportunityName.Trim();
        o.CustomerId = vm.CustomerId!.Value;
        o.LeadId = vm.LeadId;
        o.Amount = vm.Amount!.Value;
        o.Stage = vm.Stage;
        o.Probability = vm.Probability!.Value;
        o.ExpectedCloseDate = vm.ExpectedCloseDate!.Value.Date;
        o.Status = Opportunity.StatusFor(vm.Stage);
        o.Source = string.IsNullOrWhiteSpace(vm.Source) ? null : vm.Source.Trim();
        o.Notes = string.IsNullOrWhiteSpace(vm.Notes) ? null : vm.Notes.Trim();
    }

    private async Task LoadRefsAsync(Opportunity o)
    {
        await _db.Entry(o).Reference(x => x.AssignedUser).LoadAsync();
        await _db.Entry(o).Reference(x => x.Customer).LoadAsync();
    }
}
