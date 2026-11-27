using AcxiomCRM.Models;

namespace AcxiomCRM.ViewModels;

public class DashboardFilter
{
    /// <summary>today | week | month | all | custom</summary>
    public string Range { get; set; } = "all";
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
}

public class KpiCard
{
    public string Label { get; set; } = "";
    public string Value { get; set; } = "";
    public string Icon { get; set; } = "";
    public string Color { get; set; } = "primary";
    public string? Url { get; set; }
}

public class ChartSeries
{
    public List<string> Labels { get; set; } = new();
    public List<decimal> Values { get; set; } = new();
}

public class DashboardCharts
{
    public ChartSeries LeadStatus { get; set; } = new();
    public ChartSeries Pipeline { get; set; } = new();
    public ChartSeries MonthlySales { get; set; } = new();
}

public class OwnerPipelineRow
{
    public string OwnerId { get; set; } = "";
    public string OwnerName { get; set; } = "";
    public int OpenCount { get; set; }
    public decimal OpenAmount { get; set; }
    public decimal WeightedAmount { get; set; }
}

public class DashboardViewModel
{
    public DashboardFilter Filter { get; set; } = new();
    public string RangeLabel { get; set; } = "All time";
    public List<KpiCard> Kpis { get; set; } = new();
    public List<KpiCard> ExtraKpis { get; set; } = new();
    public DashboardCharts Charts { get; set; } = new();
    public List<FollowUp> Upcoming { get; set; } = new();
    public List<FollowUp> Overdue { get; set; } = new();
    public List<OwnerPipelineRow>? TeamPipeline { get; set; }
}
