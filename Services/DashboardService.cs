using System.Globalization;
using AcxiomCRM.Common;
using AcxiomCRM.Data;
using AcxiomCRM.Models;
using AcxiomCRM.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace AcxiomCRM.Services;

/// <summary>KPI cards, chart series and follow-up lists, all limited to the current user's scope.</summary>
public class DashboardService
{
    private static readonly CultureInfo Inr = new("en-IN");
    private readonly ApplicationDbContext _db;
    private readonly ScopeService _scope;
    private readonly ICurrentUser _user;

    public DashboardService(ApplicationDbContext db, ScopeService scope, ICurrentUser user)
    {
        _db = db;
        _scope = scope;
        _user = user;
    }

    public static (DateTime? From, DateTime? To, string Label) ResolveRange(DashboardFilter f)
    {
        var today = DateHelper.Today;
        switch ((f.Range ?? "all").ToLower())
        {
            case "today": return (today, today.AddDays(1), "Today");
            case "week":
                var start = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
                return (start, start.AddDays(7), "This week");
            case "month":
                var m = new DateTime(today.Year, today.Month, 1);
                return (m, m.AddMonths(1), "This month");
            case "custom":
                var from = f.From?.Date;
                var to = f.To?.Date.AddDays(1);
                return (from, to, $"{f.From:dd MMM yyyy} – {f.To:dd MMM yyyy}");
            default: return (null, null, "All time");
        }
    }

    /// <summary>Overdue follow-ups visible to the current user (header bell).</summary>
    public async Task<int> GetOverdueCountAsync()
    {
        var today = DateHelper.Today;
        var q = await _scope.ApplyAsync(_db.FollowUps.AsNoTracking());
        return await q.CountAsync(f => f.Status == FollowUpStatus.Planned && f.FollowUpDate < today);
    }

    public async Task<DashboardViewModel> GetAsync(DashboardFilter filter)
    {
        var (from, to, label) = ResolveRange(filter);
        var vm = new DashboardViewModel { Filter = filter, RangeLabel = label };

        var customers = await _scope.ApplyAsync(_db.Customers.AsNoTracking());
        var leads = await _scope.ApplyAsync(_db.Leads.AsNoTracking());
        var opps = await _scope.ApplyAsync(_db.Opportunities.AsNoTracking());
        var followUps = await _scope.ApplyAsync(_db.FollowUps.AsNoTracking());

        // The date filter applies to CreatedDate (customers/leads/opportunities) and ClosedDate (won/lost).
        if (from.HasValue) { customers = customers.Where(c => c.CreatedDate >= from); leads = leads.Where(l => l.CreatedDate >= from); }
        if (to.HasValue) { customers = customers.Where(c => c.CreatedDate < to); leads = leads.Where(l => l.CreatedDate < to); }

        var leadRows = await leads.Select(l => l.Status).ToListAsync();
        var oppRows = await opps.Select(o => new { o.Stage, o.Amount, o.Probability, o.CreatedDate, o.ClosedDate, o.AssignedTo }).ToListAsync();
        var createdInRange = oppRows.Where(o => (!from.HasValue || o.CreatedDate >= from) && (!to.HasValue || o.CreatedDate < to)).ToList();
        var closedInRange = oppRows.Where(o => o.ClosedDate.HasValue && (!from.HasValue || o.ClosedDate >= from) && (!to.HasValue || o.ClosedDate < to)).ToList();
        var open = createdInRange.Where(o => o.Stage != OpportunityStage.Won && o.Stage != OpportunityStage.Lost).ToList();

        var openLeadCount = leadRows.Count(s => s != LeadStatus.Converted && s != LeadStatus.Lost);
        vm.Kpis = new List<KpiCard>
        {
            new() { Label = "Total Customers", Value = (await customers.CountAsync()).ToString(), Icon = "bi-people", Color = "primary", Url = "/Customers" },
            new() { Label = "Total Leads", Value = leadRows.Count.ToString(), Icon = "bi-person-plus", Color = "info", Url = "/Leads" },
            new() { Label = "Open Leads", Value = openLeadCount.ToString(), Icon = "bi-person-lines-fill", Color = "secondary", Url = "/Leads" },
            new() { Label = "Total Opportunities", Value = createdInRange.Count.ToString(), Icon = "bi-briefcase", Color = "primary", Url = "/Opportunities" },
            new() { Label = "Open Opportunities", Value = open.Count.ToString(), Icon = "bi-hourglass-split", Color = "warning", Url = "/Opportunities?status=Open" },
            new() { Label = "Won Opportunities", Value = closedInRange.Count(o => o.Stage == OpportunityStage.Won).ToString(), Icon = "bi-trophy", Color = "success", Url = "/Opportunities?status=Won" },
            new() { Label = "Lost Opportunities", Value = closedInRange.Count(o => o.Stage == OpportunityStage.Lost).ToString(), Icon = "bi-x-octagon", Color = "danger", Url = "/Opportunities?status=Lost" },
            new() { Label = "Total Pipeline Value", Value = open.Sum(o => o.Amount).ToString("C0", Inr), Icon = "bi-currency-rupee", Color = "success", Url = "/Opportunities/Pipeline" },
            new() { Label = "Pending Follow-Ups", Value = (await followUps.CountAsync(f => f.Status == FollowUpStatus.Planned)).ToString(), Icon = "bi-calendar-check", Color = "info", Url = "/FollowUps?tab=pending" },
            new() { Label = "Overdue Follow-Ups", Value = (await followUps.CountAsync(f => f.Status == FollowUpStatus.Planned && f.FollowUpDate < DateHelper.Today)).ToString(), Icon = "bi-alarm", Color = "danger", Url = "/FollowUps?tab=overdue" },
        };

        // Charts
        vm.Charts.LeadStatus = new ChartSeries
        {
            Labels = Enum.GetNames<LeadStatus>().ToList(),
            Values = Enum.GetValues<LeadStatus>().Select(s => (decimal)leadRows.Count(x => x == s)).ToList()
        };
        vm.Charts.Pipeline = new ChartSeries
        {
            Labels = Enum.GetNames<OpportunityStage>().ToList(),
            Values = Enum.GetValues<OpportunityStage>().Select(s => createdInRange.Where(o => o.Stage == s).Sum(o => o.Amount)).ToList()
        };
        var firstMonth = new DateTime(DateHelper.Today.Year, DateHelper.Today.Month, 1).AddMonths(-5);
        for (var i = 0; i < 6; i++)
        {
            var mStart = firstMonth.AddMonths(i);
            var mEnd = mStart.AddMonths(1);
            vm.Charts.MonthlySales.Labels.Add(mStart.ToString("MMM yyyy"));
            vm.Charts.MonthlySales.Values.Add(oppRows.Where(o => o.Stage == OpportunityStage.Won && o.ClosedDate >= mStart && o.ClosedDate < mEnd).Sum(o => o.Amount));
        }

        // Follow-up lists
        var today = DateHelper.Today;
        var weekAhead = today.AddDays(8);
        vm.Upcoming = await followUps.Include(f => f.Customer).Include(f => f.Lead).Include(f => f.AssignedUser)
            .Where(f => f.Status == FollowUpStatus.Planned && f.FollowUpDate >= today && f.FollowUpDate < weekAhead)
            .OrderBy(f => f.FollowUpDate).Take(5).ToListAsync();
        vm.Overdue = await followUps.Include(f => f.Customer).Include(f => f.Lead).Include(f => f.AssignedUser)
            .Where(f => f.Status == FollowUpStatus.Planned && f.FollowUpDate < today)
            .OrderBy(f => f.FollowUpDate).Take(5).ToListAsync();

        // Role extras
        var isAdmin = await _scope.IsAdminAsync();
        var isManager = await _scope.IsManagerAsync();
        if (isAdmin)
        {
            var since = DateTime.UtcNow.AddDays(-7);
            vm.ExtraKpis.Add(new KpiCard { Label = "Active Users", Value = (await _db.Users.CountAsync(u => u.IsActive)).ToString(), Icon = "bi-person-check", Color = "primary", Url = "/Users" });
            vm.ExtraKpis.Add(new KpiCard { Label = "Failed Logins (7 days)", Value = (await _db.AuditLogs.CountAsync(a => a.Action == AuditActions.LoginFailed && a.CreatedDate >= since)).ToString(), Icon = "bi-shield-exclamation", Color = "danger", Url = "/AuditLogs?action=LoginFailed" });
        }
        if (isManager || isAdmin)
        {
            // Owner names only for users inside the caller's scope.
            var names = (await _scope.GetVisibleUsersAsync()).ToDictionary(u => u.Id, u => u.Name);
            vm.TeamPipeline = oppRows.Where(o => o.Stage != OpportunityStage.Won && o.Stage != OpportunityStage.Lost && names.ContainsKey(o.AssignedTo))
                .GroupBy(o => o.AssignedTo)
                .Select(g => new OwnerPipelineRow
                {
                    OwnerId = g.Key, OwnerName = names.GetValueOrDefault(g.Key, "?"), OpenCount = g.Count(),
                    OpenAmount = g.Sum(o => o.Amount), WeightedAmount = g.Sum(o => o.Amount * o.Probability / 100m)
                }).OrderByDescending(r => r.OpenAmount).ToList();
        }
        return vm;
    }
}
