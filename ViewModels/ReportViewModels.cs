using AcxiomCRM.Common;

namespace AcxiomCRM.ViewModels;

public class ReportFilter : ListQuery
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public string? Status { get; set; }
    public string? AssignedTo { get; set; }
}

public record ReportColumn(string Key, string Label, bool AlignRight = false);

public class ReportRow
{
    public List<string> Cells { get; set; } = new();
    /// <summary>Sort keys aligned with columns (compared in memory through a whitelisted column key).</summary>
    public List<IComparable?> SortKeys { get; set; } = new();
    public string? Url { get; set; }
    /// <summary>Optional links for individual cells (column index → URL).</summary>
    public Dictionary<int, string> CellUrls { get; set; } = new();
    public string? RowClass { get; set; }
}

/// <summary>Generic list report rendered by Views/Reports/Table.cshtml.</summary>
public class ReportTableViewModel
{
    public string Action { get; set; } = "";
    public string Title { get; set; } = "";
    public string DateLabel { get; set; } = "Created";
    public ReportFilter Filter { get; set; } = new();
    public List<ReportColumn> Columns { get; set; } = new();
    public PagedResult<ReportRow> Result { get; set; } = new();
    public List<string> StatusOptions { get; set; } = new();
    public List<UserOption> Users { get; set; } = new();
    public List<(string Label, string Value)> Summary { get; set; } = new();
}

public class StagePipelineRow
{
    public string Stage { get; set; } = "";
    public int Count { get; set; }
    public decimal Amount { get; set; }
    public decimal WeightedAmount { get; set; }
}

public class PipelineReportViewModel
{
    public ReportFilter Filter { get; set; } = new();
    public List<StagePipelineRow> ByStage { get; set; } = new();
    public List<OwnerPipelineRow> ByOwner { get; set; } = new();
    public decimal TotalOpenAmount { get; set; }
    public decimal TotalWeightedAmount { get; set; }
}

public class ConversionOwnerRow
{
    public string OwnerName { get; set; } = "";
    public int Leads { get; set; }
    public int Converted { get; set; }
    public int Won { get; set; }
    public int Lost { get; set; }
    public decimal ConversionRate => Leads == 0 ? 0 : Math.Round(Converted * 100m / Leads, 1);
    public decimal WinRate => Won + Lost == 0 ? 0 : Math.Round(Won * 100m / (Won + Lost), 1);
}

public class ConversionReportViewModel
{
    public ReportFilter Filter { get; set; } = new();
    public int TotalLeads { get; set; }
    public int ConvertedLeads { get; set; }
    public int NotConvertedLeads => TotalLeads - ConvertedLeads;
    public decimal ConversionRate => TotalLeads == 0 ? 0 : Math.Round(ConvertedLeads * 100m / TotalLeads, 1);
    public int Won { get; set; }
    public int Lost { get; set; }
    public decimal WinRate => Won + Lost == 0 ? 0 : Math.Round(Won * 100m / (Won + Lost), 1);
    public decimal WonAmount { get; set; }
    public decimal LostAmount { get; set; }
    public List<ConversionOwnerRow> ByOwner { get; set; } = new();
}
