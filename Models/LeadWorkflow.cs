namespace AcxiomCRM.Models;

public static class LeadWorkflow
{
    private static readonly Dictionary<LeadStatus, LeadStatus[]> Transitions = new()
    {
        [LeadStatus.New] = new[] { LeadStatus.Contacted, LeadStatus.Unqualified, LeadStatus.Lost },
        [LeadStatus.Contacted] = new[] { LeadStatus.Qualified, LeadStatus.Unqualified, LeadStatus.Lost },
        [LeadStatus.Qualified] = new[] { LeadStatus.Lost },
        [LeadStatus.Unqualified] = new[] { LeadStatus.Contacted, LeadStatus.Lost },
        [LeadStatus.Converted] = Array.Empty<LeadStatus>(),
        [LeadStatus.Lost] = Array.Empty<LeadStatus>(),
    };

    public static IReadOnlyList<LeadStatus> AllowedNext(LeadStatus current) => Transitions[current];

    /// <summary>Current status plus the statuses it may move to (for the edit dropdown).</summary>
    public static IReadOnlyList<LeadStatus> EditOptions(LeadStatus current) =>
        new[] { current }.Concat(Transitions[current]).ToList();

    public static bool CanTransition(LeadStatus from, LeadStatus to) => from == to || Transitions[from].Contains(to);

    public static bool IsClosed(LeadStatus status) => status is LeadStatus.Converted or LeadStatus.Lost;

    public static readonly LeadStatus[] InitialStatuses = { LeadStatus.New, LeadStatus.Contacted };
}
