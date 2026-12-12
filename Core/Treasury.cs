record LedgerRow(long SnapshotId, string CampaignDate, string CampaignTime, long Gold,
                 long WeeklyWages, long? GoldChange, long? WageChange);

record Treasury(List<LedgerRow> Rows, long PositiveChanges, long NegativeChanges, long Highest, long Lowest)
{
    public long NetChange => PositiveChanges + NegativeChanges;
    public double? EstimatedWeeks => Rows[^1].WeeklyWages > 0
        ? (double)Rows[^1].Gold / Rows[^1].WeeklyWages : null;

    // Only a continuous root-to-selection path is a meaningful running account.
    public static Treasury From(IEnumerable<SnapshotInfo> path)
    {
        List<LedgerRow> rows = [];
        SnapshotInfo? previous = null;
        long positive = 0, negative = 0, high = long.MinValue, low = long.MaxValue;
        foreach (var s in path) {
            if (s.ParentId != previous?.Id || (previous != null && previous.Campaign != s.Campaign))
                throw new ArgumentException("The ledger requires a single timeline from its first entry.");
            long? change = s.Gold - previous?.Gold;
            rows.Add(new(s.Id, s.CampaignDate, s.CampaignTime, s.Gold, s.WeeklyWages,
                change, s.WeeklyWages - previous?.WeeklyWages));
            if (change > 0) positive += change.Value;
            if (change < 0) negative += change.Value;
            high = Math.Max(high, s.Gold);
            low = Math.Min(low, s.Gold);
            previous = s;
        }
        if (previous == null) throw new ArgumentException("The ledger needs a snapshot.");
        return new(rows, positive, negative, high, low);
    }
}
