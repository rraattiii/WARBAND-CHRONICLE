record GarrisonStack(string Code, string Name, int Count, int Wounded, bool Prisoner);

record Settlement(string Code, string Name, string Kind, int? FactionId, string? Kingdom,
    long? Lord, string? OwnerCode, string? OwnerName, long? Prosperity, long? Relation,
    string? Status, string? BoundCode, string? BoundName, int? Buildings, long? Rents, long? Tariffs,
    string? EnterpriseProduct, float? X, float? Y, long? Garrison, long? Prisoners, GarrisonStack[]? Roster)
{
    public string Ownership => Lord switch {
        -1 => "Unassigned", -2 => "Reserved", -3 => "Declined", 0 => "Player",
        > 0 when OwnerCode != null => "Noble", _ => "Unknown"
    };
    public string Owner => OwnerName ?? Ownership;
    public string? Wealth => Prosperity switch {
        null => null, < 20 => "Very poor", < 40 => "Poor", < 60 => "Average", < 80 => "Rich", _ => "Very rich"
    };
    static readonly string[] Names = ["Manor", "Mill", "Watch tower", "School", "Messenger post", "Prison tower"];
    public string[]? Improvements => Buildings is int mask
        ? Names.Where((_, i) => (mask & (1 << i)) != 0).ToArray() : null;

    public bool OwnerChanged(Settlement old) => Ownership != "Unknown" && old.Ownership != "Unknown"
        && (OwnerCode != old.OwnerCode || Ownership != old.Ownership);
    public bool KingdomChanged(Settlement old) => FactionId != null && old.FactionId != null && FactionId != old.FactionId;
}

record SettlementVisit(long Id, string Date, string Time, Settlement? Place);

// Only the political part of a comparison belongs in the campaign journal.
// A reserved or refused fief has no confirmed holder.
record Transfer(string Code, string Name, string Kind, string? From, string? To,
                string? Holder, string? Kingdom)
{
    public static Transfer[] Between(IEnumerable<Settlement> before, IEnumerable<Settlement> after)
    {
        var previous = before.ToDictionary(s => s.Code);
        List<Transfer> changes = [];
        foreach (var s in after) {
            if (!previous.TryGetValue(s.Code, out var old) || old.Kind != s.Kind) continue;
            bool owner = s.OwnerChanged(old) && (s.OwnerCode != null || old.OwnerCode != null);
            bool control = s.KingdomChanged(old);
            if (!owner && !control) continue;
            changes.Add(new(s.Code, s.Name, s.Kind, owner ? old.OwnerCode : null, owner ? s.OwnerCode : null,
                owner ? s.Owner : null, control ? s.Kingdom : null));
        }
        return changes.ToArray();
    }
}
