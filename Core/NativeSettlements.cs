sealed partial class NativeReader
{
    sealed record Place(int Runtime, string Code, string Name, int Faction, float X, float Y,
                        long[] Slots, GarrisonStack[]? Roster);
    readonly List<Place> places = [];

    static int? CenterType(string code)
    {
        var parts = code.Split('_');
        if (parts.Length != 3 || parts[0] != "p" || !int.TryParse(parts[2], out int n) || n <= 0) return null;
        return parts[1] switch { "castle" => 2, "town" => 3, "village" => 4, _ => null };
    }

    // Resolve references only after reading every party and the saved hero records.
    Settlement[] Settlements(RealmState realm)
    {
        var walls = places.Where(p => p.Slots[0] is 2 or 3).ToDictionary(p => (long)p.Runtime);
        var lords = nobles.ToDictionary(n => (long)n.TroopId);
        string[][]? items = null;
        return places.Select(p => {
            long? Value(int index) => Slot(p.Slots, index);
            long? Range(int index, long low, long high) => Value(index) is long x && x >= low && x <= high ? x : null;
            string kind = p.Slots[0] switch { 2 => "Castle", 3 => "Town", _ => "Village" };
            bool village = kind == "Village";
            var kingdom = realm.Find(p.Faction);
            long? lord = Value(7);
            var noble = lord > 0 ? lords.GetValueOrDefault(lord.Value) : null;
            var bound = village && Value(120) is long id ? walls.GetValueOrDefault(id) : null;
            string? status = village ? Value(35) switch {
                0 => "Normal", 1 => "Being raided", 2 => "Looted", 3 => "Recovering",
                4 => "Deserted", 5 => "Under siege", _ => null
            } : Value(54) switch { -1 => "No siege", >= 0 => "Under siege", _ => null };

            // Native uses different half-open improvement ranges for villages and walls.
            int? buildings = 0;
            for (int i = village ? 130 : 134; i < (village ? 135 : 136); i++) {
                if (Value(i) == 1) buildings |= 1 << (i - 130);
                else if (Value(i) != 0) buildings = null;
            }
            string? product = null;
            if (kind == "Town" && Value(137) is long item && item > 0) {
                items ??= Definitions("item_kinds1", "itm_");
                if (item < items.Length && items[item].Length > 1) product = items[item][1].Replace('_', ' ');
            }
            return new Settlement(p.Code, p.Name, kind, kingdom?.Id, kingdom?.Name, lord,
                lord == 0 ? "trp_player" : noble?.Id, lord == 0 ? realm.Player : noble?.Name,
                Range(50, 0, 100), Range(26, -100, 100), status, bound?.Code, bound?.Name, buildings,
                Range(47, 0, long.MaxValue), kind == "Town" ? Range(48, 0, long.MaxValue) : null,
                product, float.IsFinite(p.X) ? p.X : null, float.IsFinite(p.Y) ? p.Y : null,
                p.Roster?.Where(t => !t.Prisoner).Sum(t => (long)t.Count),
                p.Roster?.Where(t => t.Prisoner).Sum(t => (long)t.Count), p.Roster);
        }).ToArray();
    }
}
