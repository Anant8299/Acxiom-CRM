using AcxiomCRM.Common;
using AcxiomCRM.Data;
using AcxiomCRM.DTOs;
using AcxiomCRM.Models;
using AcxiomCRM.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace AcxiomCRM.Services;

public class CustomerService
{
    public const string Entity = "Customer";
    public const string DuplicateEmail = "A customer with this email already exists.";
    public const string DuplicatePhone = "A customer with this phone already exists.";
    public const string HasRelatedRecords = "This customer has related opportunities or planned follow-ups and cannot be deleted. Set the status to Inactive instead.";

    private readonly ApplicationDbContext _db;
    private readonly ScopeService _scope;
    private readonly AuditService _audit;

    public CustomerService(ApplicationDbContext db, ScopeService scope, AuditService audit)
    {
        _db = db;
        _scope = scope;
        _audit = audit;
    }

    public async Task<PagedResult<CustomerListItem>> GetListAsync(CustomerListQuery q)
    {
        var query = await _scope.ApplyAsync(_db.Customers.AsNoTracking());

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim().ToLower();
            query = query.Where(c => c.CustomerName.ToLower().Contains(s) || c.Email.ToLower().Contains(s)
                                     || c.Phone.Contains(s) || (c.CompanyName != null && c.CompanyName.ToLower().Contains(s)));
        }
        if (q.Status.HasValue) query = query.Where(c => c.Status == q.Status);
        if (!string.IsNullOrEmpty(q.AssignedTo)) query = query.Where(c => c.AssignedTo == q.AssignedTo);

        query = (q.SortBy?.ToLower()) switch
        {
            "code" => q.Desc ? query.OrderByDescending(c => c.CustomerCode) : query.OrderBy(c => c.CustomerCode),
            "email" => q.Desc ? query.OrderByDescending(c => c.Email) : query.OrderBy(c => c.Email),
            "company" => q.Desc ? query.OrderByDescending(c => c.CompanyName) : query.OrderBy(c => c.CompanyName),
            "city" => q.Desc ? query.OrderByDescending(c => c.City) : query.OrderBy(c => c.City),
            "status" => q.Desc ? query.OrderByDescending(c => c.Status) : query.OrderBy(c => c.Status),
            "created" => q.Desc ? query.OrderByDescending(c => c.CreatedDate) : query.OrderBy(c => c.CreatedDate),
            "name" => q.Desc ? query.OrderByDescending(c => c.CustomerName) : query.OrderBy(c => c.CustomerName),
            _ => query.OrderByDescending(c => c.CreatedDate)
        };

        return await query.Select(c => new CustomerListItem
        {
            CustomerId = c.CustomerId, CustomerCode = c.CustomerCode, CustomerName = c.CustomerName, Email = c.Email,
            Phone = c.Phone, CompanyName = c.CompanyName, City = c.City, Status = c.Status,
            AssignedToId = c.AssignedTo, AssignedToName = c.AssignedUser != null ? c.AssignedUser.FullName : "", CreatedDate = c.CreatedDate
        }).ToPagedResultAsync(q.Page, q.PageSize);
    }

    /// <summary>Load one customer in the user's scope (with owner).</summary>
    public async Task<ServiceResult<Customer>> GetAsync(int id)
    {
        var c = await _db.Customers.Include(x => x.AssignedUser).FirstOrDefaultAsync(x => x.CustomerId == id);
        if (c == null) return ServiceResult<Customer>.NotFound();
        if (!await _scope.CanAccessOwnerAsync(c.AssignedTo)) return ServiceResult<Customer>.Forbidden();
        return ServiceResult<Customer>.Ok(c);
    }

    public async Task<ServiceResult<CustomerDetailsViewModel>> GetDetailsAsync(int id, bool includeHistory)
    {
        var r = await GetAsync(id);
        if (!r.Succeeded) return r.As<CustomerDetailsViewModel>();
        var vm = new CustomerDetailsViewModel
        {
            Customer = r.Value!,
            Opportunities = await _db.Opportunities.AsNoTracking().Include(o => o.AssignedUser)
                .Where(o => o.CustomerId == id).OrderByDescending(o => o.CreatedDate).ToListAsync(),
            FollowUps = await _db.FollowUps.AsNoTracking().Include(f => f.AssignedUser)
                .Where(f => f.CustomerId == id).OrderByDescending(f => f.FollowUpDate).ToListAsync(),
            Activities = await _db.Activities.AsNoTracking().Include(a => a.AssignedUser)
                .Where(a => a.CustomerId == id).OrderByDescending(a => a.ActivityDate).ToListAsync(),
            History = includeHistory ? await _audit.GetHistoryAsync(Entity, id.ToString()) : null
        };
        return ServiceResult<CustomerDetailsViewModel>.Ok(vm);
    }

    /// <summary>In-scope customers for dropdowns in other modules.</summary>
    public async Task<List<UserOption>> GetOptionsAsync()
    {
        var q = await _scope.ApplyAsync(_db.Customers.AsNoTracking());
        return await q.OrderBy(c => c.CustomerName)
            .Select(c => new UserOption(c.CustomerId.ToString(), c.CustomerName + " (" + c.CustomerCode + ")")).ToListAsync();
    }

    public async Task<ServiceResult<Customer>> CreateAsync(CustomerFormViewModel vm)
    {
        var errors = await ValidateAsync(vm, null);
        var owner = await _scope.ResolveAssigneeAsync(vm.AssignedTo);
        if (owner == null) errors[nameof(vm.AssignedTo)] = "You cannot assign records to this user.";
        if (errors.Count > 0) return Fail(errors);

        var c = new Customer
        {
            CustomerCode = await NextCodeAsync(),
            CreatedDate = DateTime.Now,
            CreatedBy = _scope.CurrentUserId,
            AssignedTo = owner!
        };
        Apply(c, vm);
        _db.Customers.Add(c);
        await _db.SaveChangesAsync();
        await _db.Entry(c).Reference(x => x.AssignedUser).LoadAsync();
        await _audit.LogAsync(AuditActions.Create, Entity, c.CustomerId.ToString(), newValue: CustomerDto.From(c));
        return ServiceResult<Customer>.Ok(c);
    }

    public async Task<ServiceResult<Customer>> UpdateAsync(int id, CustomerFormViewModel vm)
    {
        var r = await GetAsync(id);
        if (!r.Succeeded) return r;
        var c = r.Value!;

        var errors = await ValidateAsync(vm, id);
        var owner = await _scope.ResolveAssigneeAsync(vm.AssignedTo);
        // A SalesExecutive keeps the record on themselves; others must pick an assignable user.
        if (owner == null) errors[nameof(vm.AssignedTo)] = "You cannot assign records to this user.";
        if (errors.Count > 0) return Fail(errors);

        var old = CustomerDto.From(c);
        Apply(c, vm);
        c.AssignedTo = owner!;
        c.ModifiedDate = DateTime.Now;
        await _db.SaveChangesAsync();
        await _db.Entry(c).Reference(x => x.AssignedUser).LoadAsync();
        await _audit.LogAsync(AuditActions.Update, Entity, c.CustomerId.ToString(), old, CustomerDto.From(c));
        return ServiceResult<Customer>.Ok(c);
    }

    public async Task<ServiceResult<Customer>> DeleteAsync(int id)
    {
        var r = await GetAsync(id);
        if (!r.Succeeded) return r;
        var c = r.Value!;
        // Deleting would orphan opportunities (they require a customer) and planned follow-ups.
        if (await _db.Opportunities.AnyAsync(o => o.CustomerId == id) ||
            await _db.FollowUps.AnyAsync(f => f.CustomerId == id && f.Status == FollowUpStatus.Planned))
            return ServiceResult<Customer>.Conflict(string.Empty, HasRelatedRecords);
        var old = CustomerDto.From(c);
        c.IsDeleted = true;
        c.ModifiedDate = DateTime.Now;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(AuditActions.Delete, Entity, c.CustomerId.ToString(), old, new { IsDeleted = true });
        return ServiceResult<Customer>.Ok(c);
    }

    /// <summary>Duplicate email/phone check among non-deleted customers. Used by lead conversion too.</summary>
    public async Task<Dictionary<string, string>> CheckDuplicatesAsync(string? email, string? phone, int? excludeId)
    {
        var errors = new Dictionary<string, string>();
        var e = (email ?? "").Trim().ToLower();
        var p = (phone ?? "").Trim();
        if (e.Length > 0 && await _db.Customers.AnyAsync(c => c.Email.ToLower() == e && c.CustomerId != (excludeId ?? 0)))
            errors["Email"] = DuplicateEmail;
        if (p.Length > 0 && await _db.Customers.AnyAsync(c => c.Phone == p && c.CustomerId != (excludeId ?? 0)))
            errors["Phone"] = DuplicatePhone;
        return errors;
    }

    /// <summary>Creates a customer inside a caller-managed transaction (lead conversion). No audit, caller logs.</summary>
    public async Task<Customer> CreateEntityAsync(string name, string email, string phone, string? company, string owner)
    {
        var c = new Customer
        {
            CustomerCode = await NextCodeAsync(), CustomerName = name.Trim(), Email = email.Trim(), Phone = phone.Trim(),
            CompanyName = company, Status = CustomerStatus.Active, AssignedTo = owner,
            CreatedBy = _scope.CurrentUserId, CreatedDate = DateTime.Now
        };
        _db.Customers.Add(c);
        await _db.SaveChangesAsync();
        return c;
    }

    private async Task<Dictionary<string, string>> ValidateAsync(CustomerFormViewModel vm, int? excludeId)
    {
        var errors = new Dictionary<string, string>();
        if (string.IsNullOrWhiteSpace(vm.CustomerName)) errors[nameof(vm.CustomerName)] = "Customer Name is required.";
        if (string.IsNullOrWhiteSpace(vm.Email)) errors[nameof(vm.Email)] = "Email is required.";
        if (string.IsNullOrWhiteSpace(vm.Phone) || !System.Text.RegularExpressions.Regex.IsMatch(vm.Phone.Trim(), Validation.IndianPhoneAttribute.Pattern))
            errors[nameof(vm.Phone)] = "Enter a valid phone number.";
        if (!Enum.IsDefined(vm.Status)) errors[nameof(vm.Status)] = "Invalid status.";
        if (errors.Count == 0)
            foreach (var kv in await CheckDuplicatesAsync(vm.Email, vm.Phone, excludeId)) errors[kv.Key] = kv.Value;
        return errors;
    }

    private static void Apply(Customer c, CustomerFormViewModel vm)
    {
        c.CustomerName = vm.CustomerName.Trim();
        c.Email = vm.Email.Trim();
        c.Phone = vm.Phone.Trim();
        c.CompanyName = vm.CompanyName?.Trim();
        c.Address = vm.Address?.Trim();
        c.City = vm.City?.Trim();
        c.State = vm.State?.Trim();
        c.Status = vm.Status;
        c.Notes = vm.Notes?.Trim();
    }

    private async Task<string> NextCodeAsync()
    {
        var codes = await _db.Customers.IgnoreQueryFilters().Select(c => c.CustomerCode).ToListAsync();
        var max = codes.Select(x => int.TryParse(x.Replace("CUS-", ""), out var n) ? n : 0).DefaultIfEmpty(0).Max();
        return $"CUS-{max + 1:0000}";
    }

    private static ServiceResult<Customer> Fail(Dictionary<string, string> errors) =>
        errors.Values.Any(v => v == DuplicateEmail || v == DuplicatePhone) && errors.Count <= 2 &&
        errors.Keys.All(k => k is "Email" or "Phone")
            ? new ServiceResult<Customer> { ErrorType = ServiceErrorType.Conflict, Errors = errors }
            : ServiceResult<Customer>.Invalid(errors);
}
