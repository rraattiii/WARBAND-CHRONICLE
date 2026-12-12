using System.Text.Json.Serialization;

record Kingdom(int Id, string Code, string Name, uint Colour, bool Renamed, long? State,
               long? Leader, long? Marshal)
{
    public const string Supporters = "fac_player_supporters_faction";
    public bool IsSupporters => Code == Supporters;
    public bool Listed => !IsSupporters || State != 2;
    public bool? Active => State switch { 0 => true, 1 or 2 or 3 or 4 => false, _ => null };
    public string Status => State switch {
        0 => "Active", 1 => "Defeated", 2 => "Inactive", 3 => "Inactive rebellion",
        4 => "Rebellion beginning", _ => "Unknown"
    };
}

record RealmMember(int TroopId, string Code, string Name, int FactionId, bool? Active);

record DiplomaticSide(float? Relation, long? TruceDays, long? ProvocationDays)
{
    // Native diplomacy_faction_get_diplomatic_status_with_faction checks war before
    // timers. Do not guess how the engine rounds sub-point negative fractions.
    public string Status => Relation switch {
        null or < -1 or > 1 => "Unknown",
        <= -0.01f => "War",
        < 0 => "Unknown",
        _ => TruceDays switch { > 0 => "Truce", 0 => "Peace", _ => "Unknown" }
    };
}

record DiplomaticPair(int A, int B, DiplomaticSide Forward, DiplomaticSide Reverse, bool Active)
{
    public string Status => !Active ? "Unknown" : (Forward.Status, Reverse.Status) switch {
        ("War", "War") => "War",
        ("Peace", "Peace") => "Peace",
        ("Peace" or "Truce", "Peace" or "Truce") => "Truce",
        _ => "Unknown"
    };
    public bool Includes(int id) => A == id || B == id;
    public int Other(int id) => A == id ? B : A;
    public DiplomaticSide From(int id) => A == id ? Forward : Reverse;
}

record RealmState(int? PlayerFaction, string Player, Kingdom[] Kingdoms, DiplomaticPair[] Pairs,
                  RealmMember[] Members)
{
    public Kingdom? Find(long? id) => Kingdoms.FirstOrDefault(k => k.Id == id);
    public string? Affiliation => PlayerFaction == 0 ? "Unaffiliated" : Find(PlayerFaction)?.Name;
    // Keep a single canonical set of records in CLI output, including dormant factions.
    [JsonIgnore]
    public IEnumerable<Kingdom> Directory => Kingdoms.Where(k => k.Listed);
    [JsonIgnore]
    public IEnumerable<DiplomaticPair> ActivePairs => Pairs.Where(p => p.Active);
    public int ActiveCount(int id) => Members.Count(m => m.FactionId == id && m.Active == true);
    public string? Office(Kingdom k, long? id)
    {
        if (k.Active != true || id == null) return null;
        if (id == -1) return "Vacant";
        if (id == 0) return PlayerFaction == k.Id ? Player : null;
        return Members.FirstOrDefault(m => m.TroopId == id && m.FactionId == k.Id)?.Name;
    }
    public bool PlayerRules(Kingdom k) =>
        k.IsSupporters && k.Active == true && k.Leader == 0 && PlayerFaction == k.Id;
    public DiplomaticPair? Pair(int a, int b) =>
        Pairs.FirstOrDefault(p => p.A == Math.Min(a,b) && p.B == Math.Max(a,b));
}
