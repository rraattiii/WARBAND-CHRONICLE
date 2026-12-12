// Native 1.174. Origin describes the module definition, not current rank or allegiance.
record Noble(int TroopId, string Id, string Name, string Origin, int? FactionId, string? Faction,
             bool? Ruler, long? Occupation, long? Renown, long? Controversy, long? BaseRelation,
             long? Reputation, long? Relation, bool? Captive, string? Party, string? Center)
{
    public bool? Active => IsActive(Occupation);
    public static bool? IsActive(long? occupation) => occupation switch { 2 => true, 0 or 9 => false, _ => null };

    // Native troop_get_player_relation, including the exclusive upper limit of val_clamp.
    public static long? Effective(long? raw, long? reputation, long? honour)
    {
        if (raw == null || reputation == null) return null;
        long? adjustment = reputation switch {
            2 => -3,
            6 or 7 => honour / 3,
            1 => honour is null ? null : honour < 0 ? honour / 5 : 0,
            _ => 0
        };
        return adjustment == null ? null : Math.Clamp(checked(raw.Value + adjustment.Value), -100, 100);
    }
}

record NobleRow(Noble Noble, long? Previous, int? PreviousFactionId)
{
    public long? Change => Noble.Relation - Previous;
    public bool? FactionChanged => Noble.FactionId == null || PreviousFactionId == null
        ? null : Noble.FactionId != PreviousFactionId;
}
