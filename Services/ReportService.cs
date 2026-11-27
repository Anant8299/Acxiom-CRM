using System.Globalization;
using AcxiomCRM.Common;
using AcxiomCRM.Data;
using AcxiomCRM.Models;
using AcxiomCRM.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace AcxiomCRM.Services;

/// <summary>Read-only reports. Every query is limited by ScopeService.</summary>
public class ReportService
{
    private static readonly CultureInfo Inr = new("en-IN");
    private readonly ApplicationDbContext _db;
    private readonly ScopeService _scope;

    public ReportService(ApplicationDbContext db, ScopeService scope)
    {
        _db = db;
        _scope = scope;
    }

    private static string Money(decimal v) => v.ToString("C0", Inr);
    private static DateTime? End(DateTime? to) => to?.Date.AddDays(1);

    private async Task<Dictionary<string, string>> UserNamesAsync() =>
        await _db.Users.Select(u => new { u.Id, u.FullName }).ToDictionaryAsync(u => u.Id, u => u.FullName);

    private async Task<ReportTableViewModel> BaseAsync(string action, string title, ReportFilter f, IEnumerable<string> statuses)
        => new()
        {
            Action = action, Title = title, Filter = f, StatusOptions = statuses.ToList(),
            Users = await _scope.GetVisibleUsersAsync()
        };

    /// <summary>Sort by a whitelisted column key, then page in memory.</summary>
    private static PagedResult<ReportRow> SortAndPage(List<ReportRow> rows, List<ReportColumn> cols, ReportFilter f)
    {
        var idx = cols.FindIndex(c => string.Equals(c.Key, f.SortBy, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0)
            rows = (f.Desc ? rows.OrderByDescending(r => r.SortKeys[idx]) : rows.OrderBy(r => r.SortKeys[idx])).ToList();
        return rows.ToPagedResult(f.Page, f.PageSize);
    }

    public async Task<ReportTableViewModel> CustomersAsync(ReportFilter f)
    {
        var vm = await BaseAsync("Customers", "Customer Report", f, Enum.GetNames<CustomerStatus>());
        var q = await _scope.ApplyAsync(_db.Customers.AsNoTracking().Include(c => c.AssignedUser));
        if (!string.IsNullOrWhiteSpace(f.Search)) { var s = f.Search.Trim().ToLower(); q = q.Where(c => c.CustomerName.ToLower().Contains(s) || (c.CompanyName != null && c.CompanyName.ToLower().Contains(s)) || c.Email.ToLower().Contains(s)); }
        if (Enum.TryParse<CustomerStatus>(f.Status, out var st)) q = q.Where(c => c.Status == st);
        if (!string.IsNullOrEmpty(f.AssignedTo)) q = q.Where(c => c.AssignedTo == f.AssignedTo);
        if (f.From.HasValue) q = q.Where(c => c.CreatedDate >= f.From.Value.Date);
        if (f.To.HasValue) { var e = End(f.To); q = q.Where(c => c.CreatedDate < e); }
        var list = await q.OrderByDescending(c => c.CreatedDate).ToListAsync();

        vm.Columns = new() { new("code", "Code"), new("name", "Name"), new("company", "Company"), new("city", "City"), new("status", "Status"), new("owner", "Owner"), new("created", "Created") };
        var rows = list.Select(c => new ReportRow
        {
            Url = $"/Customers/Details/{c.CustomerId}",
            Cells = new() { c.CustomerCode, c.CustomerName, c.CompanyName ?? "", c.City ?? "", c.Status.ToString(), c.AssignedUser?.FullName ?? "", c.CreatedDate.ToString("dd MMM yyyy") },
            SortKeys = new() { c.CustomerCode, c.CustomerName, c.CompanyName ?? "", c.City ?? "", c.Status.ToString(), c.AssignedUser?.FullName ?? "", c.CreatedDate }
        }).ToList();
        vm.Summary = new() { ("Customers", list.Count.ToString()), ("Active", list.Count(c => c.Status == CustomerStatus.Active).ToString()), ("Inactive", list.Count(c => c.Status == CustomerStatus.Inactive).ToString()) };
        vm.Result = SortAndPage(rows, vm.Columns, f);
        return vm;
    }

    public async Task<ReportTableViewModel> LeadsAsync(ReportFilter f)
    {
        var vm = await BaseAsync("Leads", "Lead Report", f, Enum.GetNames<LeadStatus>());
        var q = await _scope.ApplyAsync(_db.Leads.AsNoTracking().Include(l => l.AssignedUser).Include(l => l.ConvertedCustomer));
        if (!string.IsNullOrWhiteSpace(f.Search)) { var s = f.Search.Trim().ToLower(); q = q.Where(l => l.LeadName.ToLower().Contains(s) || (l.CompanyName != null && l.CompanyName.ToLower().Contains(s))); }
        if (Enum.TryParse<LeadStatus>(f.Status, out var st)) q = q.Where(l => l.Status == st);
        if (!string.IsNullOrEmpty(f.AssignedTo)) q = q.Where(l => l.AssignedTo == f.AssignedTo);
        if (f.From.HasValue) q = q.Where(l => l.CreatedDate >= f.From.Value.Date);
        if (f.To.HasValue) { var e = End(f.To); q = q.Where(l => l.CreatedDate < e); }
        var list = await q.OrderByDescending(l => l.CreatedDate).ToListAsync();

        vm.Columns = new() { new("code", "Code"), new("name", "Name"), new("company", "Company"), new("source", "Source"), new("status", "Status"), new("priority", "Priority"), new("value", "Expected Value", true), new("converted", "Converted To / Date"), new("owner", "Owner"), new("created", "Created") };
        const int convertedCol = 7;
        var rows = list.Select(l => new ReportRow
        {
            Url = $"/Leads/Details/{l.LeadId}",
            CellUrls = l.ConvertedCustomerId.HasValue && l.ConvertedCustomer != null
                ? new Dictionary<int, string> { [convertedCol] = $"/Customers/Details/{l.ConvertedCustomerId}" } : new(),
            Cells = new() { l.LeadCode, l.LeadName, l.CompanyName ?? "", l.Source.ToString(), l.Status.ToString(), l.Priority.ToString(), Money(l.ExpectedValue), ConvertedText(l), l.AssignedUser?.FullName ?? "", l.CreatedDate.ToString("dd MMM yyyy") },
            SortKeys = new() { l.LeadCode, l.LeadName, l.CompanyName ?? "", l.Source.ToString(), l.Status.ToString(), (int)l.Priority, l.ExpectedValue, l.ConvertedDate, l.AssignedUser?.FullName ?? "", l.CreatedDate }
        }).ToList();
        vm.Summary = new() { ("Leads", list.Count.ToString()), ("Expected value", Money(list.Sum(l => l.ExpectedValue))) };
        vm.Summary.AddRange(Enum.GetValues<LeadStatus>().Select(s => (s.ToString(), list.Count(l => l.Status == s).ToString())));
        vm.Result = SortAndPage(rows, vm.Columns, f);
        return vm;
    }

    private static string ConvertedText(Lead l) =>
        l.Status != LeadStatus.Converted ? "–"
        : $"{l.ConvertedCustomer?.CustomerName ?? "Customer #" + l.ConvertedCustomerId} · {l.ConvertedDate:dd MMM yyyy}";

    public async Task<ReportTableViewModel> FollowUpsAsync(ReportFilter f)
    {
        var vm = await BaseAsync("FollowUps", "Follow-Up Report", f, Enum.GetNames<FollowUpStatus>().Append("Overdue"));
        vm.DateLabel = "Follow-up date";
        var today = DateHelper.Today;
        var q = await _scope.ApplyAsync(_db.FollowUps.AsNoTracking().Include(x => x.AssignedUser).Include(x => x.Customer).Include(x => x.Lead));
        if (!string.IsNullOrWhiteSpace(f.Search)) { var s = f.Search.Trim().ToLower(); q = q.Where(x => x.Subject.ToLower().Contains(s)); }
        if (f.Status == "Overdue") q = q.Where(x => x.Status == FollowUpStatus.Planned && x.FollowUpDate < today);
        else if (Enum.TryParse<FollowUpStatus>(f.Status, out var st)) q = q.Where(x => x.Status == st);
        if (!string.IsNullOrEmpty(f.AssignedTo)) q = q.Where(x => x.AssignedTo == f.AssignedTo);
        if (f.From.HasValue) q = q.Where(x => x.FollowUpDate >= f.From.Value.Date);
        if (f.To.HasValue) { var e = End(f.To); q = q.Where(x => x.FollowUpDate < e); }
        var list = await q.OrderBy(x => x.FollowUpDate).ToListAsync();

        vm.Columns = new() { new("date", "Date"), new("subject", "Subject"), new("type", "Type"), new("status", "Status"), new("related", "Related To"), new("owner", "Owner") };
        var rows = list.Select(x =>
        {
            var overdue = x.Status == FollowUpStatus.Planned && x.FollowUpDate.Date < today;
            var related = x.Customer?.CustomerName ?? x.Lead?.LeadName ?? (x.OpportunityId.HasValue ? $"Opportunity #{x.OpportunityId}" : "");
            return new ReportRow
            {
                Url = $"/FollowUps/Edit/{x.FollowUpId}",
                RowClass = overdue ? "table-danger" : null,
                Cells = new() { x.FollowUpDate.ToString("dd MMM yyyy"), x.Subject, x.FollowUpType.ToString(), overdue ? "Overdue" : x.Status.ToString(), related, x.AssignedUser?.FullName ?? "" },
                SortKeys = new() { x.FollowUpDate, x.Subject, x.FollowUpType.ToString(), x.Status.ToString(), related, x.AssignedUser?.FullName ?? "" }
            };
        }).ToList();
        vm.Summary = new()
        {
            ("Follow-ups", list.Count.ToString()),
            ("Pending", list.Count(x => x.Status == FollowUpStatus.Planned).ToString()),
            ("Overdue", list.Count(x => x.Status == FollowUpStatus.Planned && x.FollowUpDate.Date < today).ToString()),
            ("Completed", list.Count(x => x.Status == FollowUpStatus.Completed).ToString()),
            ("Missed", list.Count(x => x.Status == FollowUpStatus.Missed).ToString())
        };
        vm.Result = SortAndPage(rows, vm.Columns, f);
        return vm;
    }

    public async Task<ReportTableViewModel> OpportunitiesAsync(ReportFilter f)
    {
        var vm = await BaseAsync("Opportunities", "Opportunity Report", f, Enum.GetNames<OpportunityStage>());
        var q = await _scope.ApplyAsync(_db.Opportunities.AsNoTracking().Include(o => o.AssignedUser).Include(o => o.Customer));
        if (!string.IsNullOrWhiteSpace(f.Search)) { var s = f.Search.Trim().ToLower(); q = q.Where(o => o.OpportunityName.ToLower().Contains(s) || (o.Customer != null && o.Customer.CustomerName.ToLower().Contains(s))); }
        if (Enum.TryParse<OpportunityStage>(f.Status, out var st)) q = q.Where(o => o.Stage == st);
        if (!string.IsNullOrEmpty(f.AssignedTo)) q = q.Where(o => o.AssignedTo == f.AssignedTo);
        if (f.From.HasValue) q = q.Where(o => o.CreatedDate >= f.From.Value.Date);
        if (f.To.HasValue) { var e = End(f.To); q = q.Where(o => o.CreatedDate < e); }
        var list = await q.OrderByDescending(o => o.CreatedDate).ToListAsync();

        vm.Columns = new() { new("name", "Opportunity"), new("customer", "Customer"), new("stage", "Stage"), new("amount", "Amount", true), new("probability", "Probability", true), new("weighted", "Weighted", true), new("close", "Close Date"), new("owner", "Owner") };
        var rows = list.Select(o => new ReportRow
        {
            Url = $"/Opportunities/Details/{o.OpportunityId}",
            Cells = new() { o.OpportunityName, o.Customer?.CustomerName ?? "", o.Stage.ToString(), Money(o.Amount), o.Probability + "%", Money(o.WeightedAmount), o.ExpectedCloseDate.ToString("dd MMM yyyy"), o.AssignedUser?.FullName ?? "" },
            SortKeys = new() { o.OpportunityName, o.Customer?.CustomerName ?? "", (int)o.Stage, o.Amount, o.Probability, o.WeightedAmount, o.ExpectedCloseDate, o.AssignedUser?.FullName ?? "" }
        }).ToList();
        vm.Summary = new() { ("Opportunities", list.Count.ToString()), ("Total amount", Money(list.Sum(o => o.Amount))), ("Weighted", Money(list.Sum(o => o.WeightedAmount))) };
        vm.Result = SortAndPage(rows, vm.Columns, f);
        return vm;
    }

    public async Task<PipelineReportViewModel> PipelineAsync(ReportFilter f)
    {
        var q = await _scope.ApplyAsync(_db.Opportunities.AsNoTracking());
        if (f.From.HasValue) q = q.Where(o => o.CreatedDate >= f.From.Value.Date);
        if (f.To.HasValue) { var e = End(f.To); q = q.Where(o => o.CreatedDate < e); }
        var list = await q.Select(o => new { o.Stage, o.Amount, o.Probability, o.AssignedTo }).ToListAsync();
        var names = await UserNamesAsync();
        var open = list.Where(o => o.Stage != OpportunityStage.Won && o.Stage != OpportunityStage.Lost).ToList();

        return new PipelineReportViewModel
        {
            Filter = f,
            ByStage = Enum.GetValues<OpportunityStage>().Select(s =>
            {
                var g = list.Where(o => o.Stage == s).ToList();
                return new StagePipelineRow { Stage = s.ToString(), Count = g.Count, Amount = g.Sum(o => o.Amount), WeightedAmount = g.Sum(o => o.Amount * o.Probability / 100m) };
            }).ToList(),
            ByOwner = open.GroupBy(o => o.AssignedTo).Select(g => new OwnerPipelineRow
            {
                OwnerId = g.Key, OwnerName = names.GetValueOrDefault(g.Key, "?"), OpenCount = g.Count(),
                OpenAmount = g.Sum(o => o.Amount), WeightedAmount = g.Sum(o => o.Amount * o.Probability / 100m)
            }).OrderByDescending(r => r.OpenAmount).ToList(),
            TotalOpenAmount = open.Sum(o => o.Amount),
            TotalWeightedAmount = open.Sum(o => o.Amount * o.Probability / 100m)
        };
    }

    public async Task<ConversionReportViewModel> ConversionAsync(ReportFilter f)
    {
        var leads = await _scope.ApplyAsync(_db.Leads.AsNoTracking());
        var opps = await _scope.ApplyAsync(_db.Opportunities.AsNoTracking());
        if (f.From.HasValue) { leads = leads.Where(l => l.CreatedDate >= f.From.Value.Date); opps = opps.Where(o => o.CreatedDate >= f.From.Value.Date); }
        if (f.To.HasValue) { var e = End(f.To); leads = leads.Where(l => l.CreatedDate < e); opps = opps.Where(o => o.CreatedDate < e); }
        var leadList = await leads.Select(l => new { l.Status, l.AssignedTo }).ToListAsync();
        var oppList = await opps.Select(o => new { o.Stage, o.Amount, o.AssignedTo }).ToListAsync();
        var names = await UserNamesAsync();

        var owners = leadList.Select(l => l.AssignedTo).Concat(oppList.Select(o => o.AssignedTo)).Distinct();
        return new ConversionReportViewModel
        {
            Filter = f,
            TotalLeads = leadList.Count,
            ConvertedLeads = leadList.Count(l => l.Status == LeadStatus.Converted),
            Won = oppList.Count(o => o.Stage == OpportunityStage.Won),
            Lost = oppList.Count(o => o.Stage == OpportunityStage.Lost),
            WonAmount = oppList.Where(o => o.Stage == OpportunityStage.Won).Sum(o => o.Amount),
            LostAmount = oppList.Where(o => o.Stage == OpportunityStage.Lost).Sum(o => o.Amount),
            ByOwner = owners.Select(id => new ConversionOwnerRow
            {
                OwnerName = names.GetValueOrDefault(id, "?"),
                Leads = leadList.Count(l => l.AssignedTo == id),
                Converted = leadList.Count(l => l.AssignedTo == id && l.Status == LeadStatus.Converted),
                Won = oppList.Count(o => o.AssignedTo == id && o.Stage == OpportunityStage.Won),
                Lost = oppList.Count(o => o.AssignedTo == id && o.Stage == OpportunityStage.Lost)
            }).OrderBy(r => r.OwnerName).ToList()
        };
    }

    /// <summary>Audit action counts per user (users in scope). Admin/Manager only (enforced by the controller).</summary>
    public async Task<ReportTableViewModel> UserActivityAsync(ReportFilter f)
    {
        var vm = await BaseAsync("UserActivity", "User Activity Report", f, Array.Empty<string>());
        var ids = await _scope.GetVisibleUserIdsAsync();
        var q = _db.AuditLogs.AsNoTracking().Where(a => a.UserId != null);
        if (ids != null) q = q.Where(a => ids.Contains(a.UserId!));
        if (!string.IsNullOrEmpty(f.AssignedTo)) q = q.Where(a => a.UserId == f.AssignedTo);
        if (f.From.HasValue) { var s = f.From.Value.Date.ToUniversalTime(); q = q.Where(a => a.CreatedDate >= s); }
        if (f.To.HasValue) { var e = End(f.To)!.Value.ToUniversalTime(); q = q.Where(a => a.CreatedDate < e); }
        var list = await q.Select(a => new { a.UserId, a.Action, a.CreatedDate }).ToListAsync();
        var names = await UserNamesAsync();

        string[] tracked = { AuditActions.Login, AuditActions.Create, AuditActions.Update, AuditActions.Delete, AuditActions.StatusChange, AuditActions.Convert, AuditActions.Complete };
        vm.Columns = new() { new("user", "User") };
        vm.Columns.AddRange(tracked.Select(t => new ReportColumn(t.ToLower(), t, true)));
        vm.Columns.Add(new("total", "Total", true));
        vm.Columns.Add(new("last", "Last Activity (UTC)"));
        vm.DateLabel = "Activity date";

        var rows = list.GroupBy(a => a.UserId!).Select(g =>
        {
            var name = names.GetValueOrDefault(g.Key, g.Key);
            var counts = tracked.Select(t => g.Count(a => a.Action == t)).ToList();
            var last = g.Max(a => a.CreatedDate);
            var row = new ReportRow { Url = $"/AuditLogs?userId={g.Key}" };
            row.Cells.Add(name); row.SortKeys.Add(name);
            foreach (var c in counts) { row.Cells.Add(c.ToString()); row.SortKeys.Add(c); }
            row.Cells.Add(g.Count().ToString()); row.SortKeys.Add(g.Count());
            row.Cells.Add(last.ToString("dd MMM yyyy HH:mm")); row.SortKeys.Add(last);
            return row;
        }).OrderByDescending(r => r.SortKeys[^2]).ToList();
        vm.Summary = new() { ("Users", rows.Count.ToString()), ("Events", list.Count.ToString()) };
        vm.Result = SortAndPage(rows, vm.Columns, f);
        return vm;
    }
}
