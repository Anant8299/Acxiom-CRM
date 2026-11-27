using System.Text.RegularExpressions;
using AcxiomCRM.Common;
using AcxiomCRM.Data;
using AcxiomCRM.DTOs;
using AcxiomCRM.Models;
using AcxiomCRM.Validation;
using AcxiomCRM.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace AcxiomCRM.Services;

public class LeadService
{
    public const string HasRelatedRecords = "This lead has related opportunities or planned follow-ups and cannot be deleted. Set the status to Lost or Unqualified instead.";
    public const string Entity = "Lead";
    public const string ClosedMessage = "Lead is closed and cannot be edited.";
    public const string NotQualifiedMessage = "Only qualified leads can be converted.";
    public const string DuplicateSummary = "A matching customer exists — choose 'Use existing customer'.";

    private readonly ApplicationDbContext _db;
    private readonly ScopeService _scope;
    private readonly AuditService _audit;
    private readonly CustomerService _customers;

    public LeadService(ApplicationDbContext db, ScopeService scope, AuditService audit, CustomerService customers)
    {
        _db = db;
        _scope = scope;
        _audit = audit;
        _customers = customers;
    }

    public async Task<PagedResult<LeadListItem>> GetListAsync(LeadListQuery q)
    {
        var query = await _scope.ApplyAsync(_db.Leads.AsNoTracking());

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim().ToLower();
            query = query.Where(l => l.LeadName.ToLower().Contains(s)
                                     || (l.CompanyName != null && l.CompanyName.ToLower().Contains(s))
                                     || (l.Email != null && l.Email.ToLower().Contains(s)));
        }
        if (q.Status.HasValue) query = query.Where(l => l.Status == q.Status);
        if (q.Source.HasValue) query = query.Where(l => l.Source == q.Source);
        if (!string.IsNullOrEmpty(q.AssignedTo)) query = query.Where(l => l.AssignedTo == q.AssignedTo);

        query = (q.SortBy?.ToLower()) switch
        {
            "code" => q.Desc ? query.OrderByDescending(l => l.LeadCode) : query.OrderBy(l => l.LeadCode),
            "name" => q.Desc ? query.OrderByDescending(l => l.LeadName) : query.OrderBy(l => l.LeadName),
            "company" => q.Desc ? query.OrderByDescending(l => l.CompanyName) : query.OrderBy(l => l.CompanyName),
            "source" => q.Desc ? query.OrderByDescending(l => l.Source) : query.OrderBy(l => l.Source),
            "status" => q.Desc ? query.OrderByDescending(l => l.Status) : query.OrderBy(l => l.Status),
            "priority" => q.Desc ? query.OrderByDescending(l => l.Priority) : query.OrderBy(l => l.Priority),
            "value" => q.Desc ? query.OrderByDescending(l => (double)l.ExpectedValue) : query.OrderBy(l => (double)l.ExpectedValue),
            "created" => q.Desc ? query.OrderByDescending(l => l.CreatedDate) : query.OrderBy(l => l.CreatedDate),
            _ => query.OrderByDescending(l => l.CreatedDate)
        };

        return await query.Select(l => new LeadListItem
        {
            LeadId = l.LeadId, LeadCode = l.LeadCode, LeadName = l.LeadName, Email = l.Email, Phone = l.Phone,
            CompanyName = l.CompanyName, Source = l.Source, Status = l.Status, Priority = l.Priority,
            ExpectedValue = l.ExpectedValue, AssignedToId = l.AssignedTo,
            AssignedToName = l.AssignedUser != null ? l.AssignedUser.FullName : "",
            CreatedDate = l.CreatedDate, ConvertedCustomerId = l.ConvertedCustomerId
        }).ToPagedResultAsync(q.Page, q.PageSize);
    }

    /// <summary>Load one lead in the user's scope (with owner).</summary>
    public async Task<ServiceResult<Lead>> GetAsync(int id)
    {
        var l = await _db.Leads.Include(x => x.AssignedUser).FirstOrDefaultAsync(x => x.LeadId == id);
        if (l == null) return ServiceResult<Lead>.NotFound();
        if (!await _scope.CanAccessOwnerAsync(l.AssignedTo)) return ServiceResult<Lead>.Forbidden();
        return ServiceResult<Lead>.Ok(l);
    }

    public async Task<ServiceResult<LeadDetailsViewModel>> GetDetailsAsync(int id, bool includeHistory)
    {
        var r = await GetAsync(id);
        if (!r.Succeeded) return r.As<LeadDetailsViewModel>();
        var lead = r.Value!;
        if (lead.ConvertedCustomerId.HasValue)
            await _db.Entry(lead).Reference(x => x.ConvertedCustomer).LoadAsync();
        var vm = new LeadDetailsViewModel
        {
            Lead = lead,
            Opportunities = await _db.Opportunities.AsNoTracking().Include(o => o.AssignedUser).Include(o => o.Customer)
                .Where(o => o.LeadId == id).OrderByDescending(o => o.CreatedDate).ToListAsync(),
            FollowUps = await _db.FollowUps.AsNoTracking().Include(f => f.AssignedUser)
                .Where(f => f.LeadId == id).OrderByDescending(f => f.FollowUpDate).ToListAsync(),
            Activities = await _db.Activities.AsNoTracking().Include(a => a.AssignedUser)
                .Where(a => a.LeadId == id).OrderByDescending(a => a.ActivityDate).ToListAsync(),
            History = includeHistory ? await _audit.GetHistoryAsync(Entity, id.ToString()) : null
        };
        return ServiceResult<LeadDetailsViewModel>.Ok(vm);
    }

    /// <summary>In-scope leads for dropdowns in other modules.</summary>
    public async Task<List<UserOption>> GetOptionsAsync()
    {
        var q = await _scope.ApplyAsync(_db.Leads.AsNoTracking());
        return await q.OrderBy(l => l.LeadName)
            .Select(l => new UserOption(l.LeadId.ToString(), l.LeadName + " (" + l.LeadCode + ")")).ToListAsync();
    }

    public async Task<ServiceResult<Lead>> CreateAsync(LeadFormViewModel vm)
    {
        var errors = Validate(vm);
        if (!LeadWorkflow.InitialStatuses.Contains(vm.Status))
            errors[nameof(vm.Status)] = "New leads must start as New or Contacted.";
        var owner = await _scope.ResolveAssigneeAsync(vm.AssignedTo);
        if (owner == null) errors[nameof(vm.AssignedTo)] = "You cannot assign records to this user.";
        if (errors.Count > 0) return ServiceResult<Lead>.Invalid(errors);

        var l = new Lead
        {
            LeadCode = await NextCodeAsync(),
            CreatedDate = DateTime.Now,
            CreatedBy = _scope.CurrentUserId,
            AssignedTo = owner!,
            Status = vm.Status
        };
        Apply(l, vm);
        _db.Leads.Add(l);
        await _db.SaveChangesAsync();
        await _db.Entry(l).Reference(x => x.AssignedUser).LoadAsync();
        await _audit.LogAsync(AuditActions.Create, Entity, l.LeadId.ToString(), newValue: LeadDto.From(l));
        return ServiceResult<Lead>.Ok(l);
    }

    public async Task<ServiceResult<Lead>> UpdateAsync(int id, LeadFormViewModel vm)
    {
        var r = await GetAsync(id);
        if (!r.Succeeded) return r;
        var l = r.Value!;

        if (LeadWorkflow.IsClosed(l.Status)) return ServiceResult<Lead>.Conflict(string.Empty, ClosedMessage);

        var errors = Validate(vm);
        if (errors.Count == 0 && !LeadWorkflow.CanTransition(l.Status, vm.Status))
            return ServiceResult<Lead>.Conflict(nameof(vm.Status), $"Cannot change lead status from {l.Status} to {vm.Status}.");
        var owner = await _scope.ResolveAssigneeAsync(vm.AssignedTo);
        if (owner == null) errors[nameof(vm.AssignedTo)] = "You cannot assign records to this user.";
        if (errors.Count > 0) return ServiceResult<Lead>.Invalid(errors);

        var old = LeadDto.From(l);
        var oldStatus = l.Status;
        Apply(l, vm);
        l.Status = vm.Status;
        l.AssignedTo = owner!;
        l.ModifiedDate = DateTime.Now;
        await _db.SaveChangesAsync();
        await _db.Entry(l).Reference(x => x.AssignedUser).LoadAsync();
        var updated = LeadDto.From(l);
        await _audit.LogAsync(AuditActions.Update, Entity, l.LeadId.ToString(), old, updated);
        if (oldStatus != l.Status)
            await _audit.LogAsync(AuditActions.StatusChange, Entity, l.LeadId.ToString(),
                new { Status = oldStatus.ToString() }, new { Status = l.Status.ToString() });
        return ServiceResult<Lead>.Ok(l);
    }

    public async Task<ServiceResult<Lead>> DeleteAsync(int id)
    {
        var r = await GetAsync(id);
        if (!r.Succeeded) return r;
        var l = r.Value!;
        if (await _db.Opportunities.AnyAsync(o => o.LeadId == id) ||
            await _db.FollowUps.AnyAsync(f => f.LeadId == id && f.Status == FollowUpStatus.Planned))
            return ServiceResult<Lead>.Conflict(string.Empty, HasRelatedRecords);
        var old = LeadDto.From(l);
        l.IsDeleted = true;
        l.ModifiedDate = DateTime.Now;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(AuditActions.Delete, Entity, l.LeadId.ToString(), old, new { IsDeleted = true });
        return ServiceResult<Lead>.Ok(l);
    }

    /// <summary>Prefilled conversion form for a qualified lead.</summary>
    public async Task<ServiceResult<LeadConvertViewModel>> GetConvertFormAsync(int id)
    {
        var r = await GetAsync(id);
        if (!r.Succeeded) return r.As<LeadConvertViewModel>();
        var l = r.Value!;
        if (l.Status != LeadStatus.Qualified) return ServiceResult<LeadConvertViewModel>.Conflict(string.Empty, NotQualifiedMessage);
        var vm = new LeadConvertViewModel
        {
            LeadId = l.LeadId, LeadCode = l.LeadCode, LeadName = l.LeadName,
            CustomerName = l.LeadName, CustomerEmail = l.Email, CustomerPhone = l.Phone, CustomerCompany = l.CompanyName,
            OpportunityName = string.IsNullOrWhiteSpace(l.CompanyName) ? l.LeadName : l.CompanyName,
            OpportunityAmount = l.ExpectedValue > 0 ? l.ExpectedValue : null,
            Probability = 20,
            ExpectedCloseDate = DateHelper.Today.AddDays(30)
        };
        await FillConvertOptionsAsync(vm);
        return ServiceResult<LeadConvertViewModel>.Ok(vm);
    }

    public async Task FillConvertOptionsAsync(LeadConvertViewModel vm) => vm.Customers = await _customers.GetOptionsAsync();

    /// <summary>Convert a qualified lead into a customer (new or existing) and optionally an opportunity, in one transaction.</summary>
    /// <summary>Conversion business rules without saving (used to merge with field errors on the form).</summary>
    public async Task<Dictionary<string, string>> ValidateConvertAsync(LeadConvertViewModel vm) =>
        (await ValidateConvertCoreAsync(vm)).Errors;

    private async Task<(Dictionary<string, string> Errors, Customer? Existing)> ValidateConvertCoreAsync(LeadConvertViewModel vm)
    {
        var errors = new Dictionary<string, string>();
        var createNew = vm.CustomerMode != LeadConvertViewModel.ModeExisting;
        Customer? existing = null;

        if (createNew)
        {
            if (string.IsNullOrWhiteSpace(vm.CustomerName)) errors[nameof(vm.CustomerName)] = "Customer Name is required.";
            else if (vm.CustomerName.Trim().Length > 100) errors[nameof(vm.CustomerName)] = "Customer Name cannot exceed 100 characters.";
            if (string.IsNullOrWhiteSpace(vm.CustomerEmail)) errors[nameof(vm.CustomerEmail)] = "Email is required.";
            else if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(vm.CustomerEmail.Trim()))
                errors[nameof(vm.CustomerEmail)] = "Enter a valid email address.";
            if (string.IsNullOrWhiteSpace(vm.CustomerPhone)) errors[nameof(vm.CustomerPhone)] = "Phone is required.";
            else if (!Regex.IsMatch(vm.CustomerPhone.Trim(), IndianPhoneAttribute.Pattern))
                errors[nameof(vm.CustomerPhone)] = "Enter a valid phone number.";
            if (errors.Count == 0)
            {
                var dups = await _customers.CheckDuplicatesAsync(vm.CustomerEmail, vm.CustomerPhone, null);
                if (dups.TryGetValue("Email", out var e)) errors[nameof(vm.CustomerEmail)] = e;
                if (dups.TryGetValue("Phone", out var p)) errors[nameof(vm.CustomerPhone)] = p;
                if (dups.Count > 0) errors[string.Empty] = DuplicateSummary;
            }
        }
        else
        {
            if (!vm.ExistingCustomerId.HasValue) errors[nameof(vm.ExistingCustomerId)] = "Select a customer.";
            else
            {
                var cr = await _customers.GetAsync(vm.ExistingCustomerId.Value);
                if (!cr.Succeeded) errors[nameof(vm.ExistingCustomerId)] = "Select a valid customer.";
                else existing = cr.Value;
            }
        }

        if (vm.CreateOpportunity)
        {
            if (string.IsNullOrWhiteSpace(vm.OpportunityName)) errors[nameof(vm.OpportunityName)] = "Opportunity Name is required.";
            else if (vm.OpportunityName.Trim().Length > 150) errors[nameof(vm.OpportunityName)] = "Opportunity Name cannot exceed 150 characters.";
            if (vm.OpportunityAmount is not > 0) errors[nameof(vm.OpportunityAmount)] = "Opportunity Amount must be greater than 0.";
            if (vm.Probability is null or < 0 or > 100) errors[nameof(vm.Probability)] = "Probability must be between 0 and 100.";
            if (vm.ExpectedCloseDate == null) errors[nameof(vm.ExpectedCloseDate)] = "Expected Close Date is required.";
            else if (vm.ExpectedCloseDate.Value.Date < DateHelper.Today)
                errors[nameof(vm.ExpectedCloseDate)] = "Expected Close Date cannot be in the past.";
        }

        return (errors, existing);
    }

    public async Task<ServiceResult<Customer>> ConvertAsync(int id, LeadConvertViewModel vm)
    {
        var r = await GetAsync(id);
        if (!r.Succeeded) return r.As<Customer>();
        var lead = r.Value!;
        if (lead.Status != LeadStatus.Qualified) return ServiceResult<Customer>.Conflict(string.Empty, NotQualifiedMessage);

        var (errors, existing) = await ValidateConvertCoreAsync(vm);
        if (errors.Count > 0) return ServiceResult<Customer>.Invalid(errors);

        var oldLead = LeadDto.From(lead);
        await using var tx = await _db.Database.BeginTransactionAsync();

        var customer = existing ?? await _customers.CreateEntityAsync(
            vm.CustomerName!, vm.CustomerEmail!, vm.CustomerPhone!, string.IsNullOrWhiteSpace(vm.CustomerCompany) ? null : vm.CustomerCompany.Trim(),
            lead.AssignedTo);

        Opportunity? opp = null;
        if (vm.CreateOpportunity)
        {
            opp = new Opportunity
            {
                OpportunityName = vm.OpportunityName!.Trim(),
                CustomerId = customer.CustomerId,
                LeadId = lead.LeadId,
                Amount = vm.OpportunityAmount!.Value,
                Probability = vm.Probability!.Value,
                ExpectedCloseDate = vm.ExpectedCloseDate!.Value.Date,
                Stage = OpportunityStage.Qualification,
                Status = OpportunityStatus.Open,
                Source = lead.Source.ToString(),
                AssignedTo = lead.AssignedTo,
                CreatedBy = _scope.CurrentUserId,
                CreatedDate = DateTime.Now
            };
            _db.Opportunities.Add(opp);
            await _db.SaveChangesAsync();
        }

        lead.Status = LeadStatus.Converted;
        lead.ConvertedCustomerId = customer.CustomerId;
        lead.ConvertedOpportunityId = opp?.OpportunityId;
        lead.ConvertedDate = DateTime.Now;
        lead.ModifiedDate = DateTime.Now;
        await _db.SaveChangesAsync();

        await _audit.LogAsync(AuditActions.Convert, Entity, lead.LeadId.ToString(), oldLead, LeadDto.From(lead));
        if (existing == null)
        {
            await _db.Entry(customer).Reference(x => x.AssignedUser).LoadAsync();
            await _audit.LogAsync(AuditActions.Create, CustomerService.Entity, customer.CustomerId.ToString(),
                newValue: CustomerDto.From(customer));
        }
        if (opp != null)
            await _audit.LogAsync(AuditActions.Create, "Opportunity", opp.OpportunityId.ToString(),
                newValue: new LeadConvertedOpportunityDto(opp.OpportunityId, opp.OpportunityName, opp.CustomerId, opp.LeadId,
                    opp.Amount, opp.Stage, opp.Probability, opp.ExpectedCloseDate, opp.Status, opp.AssignedTo));

        await tx.CommitAsync();
        return ServiceResult<Customer>.Ok(customer);
    }

    private static Dictionary<string, string> Validate(LeadFormViewModel vm)
    {
        var errors = new Dictionary<string, string>();
        if (string.IsNullOrWhiteSpace(vm.LeadName)) errors[nameof(vm.LeadName)] = "Lead Name is required.";
        else if (vm.LeadName.Trim().Length > 100) errors[nameof(vm.LeadName)] = "Lead Name cannot exceed 100 characters.";
        if (!string.IsNullOrWhiteSpace(vm.Email) && !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(vm.Email.Trim()))
            errors[nameof(vm.Email)] = "Enter a valid email address.";
        if (!string.IsNullOrWhiteSpace(vm.Phone) && !Regex.IsMatch(vm.Phone.Trim(), IndianPhoneAttribute.Pattern))
            errors[nameof(vm.Phone)] = "Enter a valid phone number.";
        if (!Enum.IsDefined(vm.Source)) errors[nameof(vm.Source)] = "Invalid source.";
        if (!Enum.IsDefined(vm.Status)) errors[nameof(vm.Status)] = "Invalid status.";
        if (!Enum.IsDefined(vm.Priority)) errors[nameof(vm.Priority)] = "Invalid priority.";
        if (vm.ExpectedValue < 0 || vm.ExpectedValue > 10000000)
            errors[nameof(vm.ExpectedValue)] = "Expected Value must be between 0 and 10,000,000.";
        return errors;
    }

    private static void Apply(Lead l, LeadFormViewModel vm)
    {
        l.LeadName = vm.LeadName.Trim();
        l.Email = string.IsNullOrWhiteSpace(vm.Email) ? null : vm.Email.Trim();
        l.Phone = string.IsNullOrWhiteSpace(vm.Phone) ? null : vm.Phone.Trim();
        l.CompanyName = string.IsNullOrWhiteSpace(vm.CompanyName) ? null : vm.CompanyName.Trim();
        l.Source = vm.Source;
        l.Priority = vm.Priority;
        l.ExpectedValue = vm.ExpectedValue;
        l.Notes = vm.Notes?.Trim();
    }

    private async Task<string> NextCodeAsync()
    {
        var codes = await _db.Leads.IgnoreQueryFilters().Select(l => l.LeadCode).ToListAsync();
        var max = codes.Select(x => int.TryParse(x.Replace("LED-", ""), out var n) ? n : 0).DefaultIfEmpty(0).Max();
        return $"LED-{max + 1:0000}";
    }
}
