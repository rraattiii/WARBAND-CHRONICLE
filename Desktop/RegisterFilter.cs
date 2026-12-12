namespace WarbandChronicle;

sealed class RegisterFilter
{
    public static readonly string[] Options = ["All nobles", "Rulers", "Positive", "Neutral", "Negative",
        "Changed", "Unknown", "Claimants", "Active", "Inactive"];
    public string Search = "", Group = Options[0];
    public int? Faction;
    public int Sort;
    public bool Descending;

    public List<NobleRow> Apply(IEnumerable<NobleRow> rows)
    {
        string term = Search.Trim();
        // A name query such as "King" must not match every trp_kingdom_* identifier.
        bool byId = term.StartsWith("trp_", StringComparison.OrdinalIgnoreCase);
        var matches = rows.Where(r =>
            (Faction == null || Faction == r.Noble.FactionId) &&
            (byId ? r.Noble.Id.StartsWith(term, StringComparison.OrdinalIgnoreCase)
                  : r.Noble.Name.Contains(term, StringComparison.OrdinalIgnoreCase)) &&
            Group switch {
                "Rulers" => r.Noble.Ruler == true,
                "Positive" => r.Noble.Relation > 0,
                "Neutral" => r.Noble.Relation == 0,
                "Negative" => r.Noble.Relation < 0,
                "Changed" => r.Change is < 0 or > 0,
                "Unknown" => r.Noble.Relation == null,
                "Claimants" => r.Noble.Origin == "claimant",
                "Active" => r.Noble.Active == true,
                "Inactive" => r.Noble.Active == false,
                _ => true
            });
        IComparable? Key(NobleRow row) => Sort switch {
            1 => row.Noble.Faction, 2 => row.Noble.Relation, 3 => row.Change, 4 => row.Noble.Renown,
            _ => row.Noble.Name
        };
        var known = matches.OrderBy(r => Key(r) == null);
        return (Descending ? known.ThenByDescending(Key) : known.ThenBy(Key))
            .ThenBy(r => r.Noble.Name).ThenBy(r => r.Noble.TroopId).ToList();
    }
}
