record Ration(string Code, string Name, int Modifier, int? Units, int? Bonus)
{
    public bool Spoiled => Modifier == 41;
    public string Condition => Modifier switch {
        0 => "Ordinary", 37 => "Fresh", 38 => "Day old", 39 => "Two days old",
        40 => "Smelling", 41 => "Rotten", _ => $"Modifier {Modifier}"
    };
}

record Provisions(Ration[] Food, int Unknown)
{
    public IEnumerable<Ration> Usable => Food.Where(f => !f.Spoiled && f.Units > 0);
    public bool Complete => Unknown == 0 && Food.All(f => f.Spoiled || f.Units != null);
    public int? Total => Complete ? Usable.Sum(f => f.Units) : null;
    public int? Variety => Complete ? Usable.DistinctBy(f => f.Code).Count() : null;
    public int? FoodBonus => !Complete || Usable.Any(f => f.Bonus == null) ? null :
        Usable.DistinctBy(f => f.Code).Sum(f => f.Bonus * 3 / 2);

    // Native's 14 hour simple trigger sums member stacks including heroes.
    public static long? PerMeal(long members) => members > 0 ? Math.Max(1, members / 3) : null;
    public double? Days(long members) => Total * 14.0 / (24.0 * PerMeal(members));
    public static int? Points(float? raw) => raw is >= 0 and <= 1 ? (int)Math.Round(raw.Value * 100.0) : null;
}

sealed partial class NativeReader
{
    readonly List<(int Id, uint Flags)> pack = [];

    Provisions? ReadProvisions(int count)
    {
        // Native consume_food and get_player_party_morale_values both use this half-open range.
        var definitions = File.ReadLines(Path.Combine(directory, "item_kinds1.txt"))
            .Where(s => s.TrimStart().StartsWith("itm_", StringComparison.Ordinal))
            .Select(s => s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToArray();
        int first = Array.FindIndex(definitions, r => r[0] == "itm_smoked_fish");
        int end = Array.FindIndex(definitions, r => r[0] == "itm_siege_supply");
        var bonuses = new Dictionary<int, int>();
        for (int i = 0; i < count; i++) {
            if (i < first || i >= end) { SkipSlots(); continue; }
            if (Slot(ReadSlots(2), 1) is long bonus && bonus is >= 0 and <= 100)
                bonuses[i] = (int)bonus;
        }
        if (definitions.Length != count || first != 110 || end != 125) return null;
        List<Ration> food = [];
        int unknown = 0;
        foreach (var (id, bits) in pack) {
            if (id == -1) continue;
            if (id < 0 || id >= count) { unknown++; continue; }
            if (id < first || id >= end) continue;
            var row = definitions[id];
            if (row.Length < 4 || !int.TryParse(row[3], out int meshes) || meshes is < 1 or > 100) {
                unknown++;
                continue;
            }
            int field = 18 + meshes * 2;
            int mod = (int)(bits >> 24);
            int spent = (int)(bits & 255);
            int? units = field < row.Length && int.TryParse(row[field], out int capacity)
                && capacity is >= 1 and <= 255 && spent <= capacity && (bits & 0xffff00) == 0
                && (mod == 0 || mod is >= 37 and <= 41) ? capacity - spent : null;
            food.Add(new(row[0], row[1].Replace('_', ' '), mod, units,
                bonuses.TryGetValue(id, out int bonus) ? bonus : null));
        }
        return new(food.ToArray(), unknown);
    }
}
