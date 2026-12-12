using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

sealed class SettlementFilter
{
    public static readonly string[] Groups = ["All places", "Towns", "Castles", "Villages",
        "Player-owned", "Unassigned", "New owners", "Changed hands", "Raided villages", "Under siege"];
    public static readonly string[] Orders = ["Name", "Kingdom", "Owner", "Prosperity", "Relation", "Garrison"];
    public string Search = "", Group = Groups[0], Order = Orders[0];
    public int? Faction;
    public bool Descending;

    public List<Settlement> Apply(IEnumerable<Settlement> places, Transfer[] changes)
    {
        string term = Search.Trim();
        var rows = places.Where(s => (Faction == null || s.FactionId == Faction) &&
            s.Name.Contains(term, StringComparison.OrdinalIgnoreCase) && Group switch {
                "Towns" => s.Kind == "Town", "Castles" => s.Kind == "Castle", "Villages" => s.Kind == "Village",
                "Player-owned" => s.Lord == 0, "Unassigned" => s.Lord == -1,
                "Changed hands" => changes.Any(c => c.Code == s.Code),
                "New owners" => changes.Any(c => c.Code == s.Code && c.Holder != null),
                "Raided villages" => s.Kind == "Village" && s.Status is "Being raided" or "Looted" or "Recovering",
                "Under siege" => s.Status == "Under siege", _ => true
            });
        IComparable? Key(Settlement s) => Order switch {
            "Kingdom" => s.Kingdom, "Owner" => s.Ownership == "Unknown" ? null : s.Owner,
            "Prosperity" => s.Prosperity, "Relation" => s.Relation, "Garrison" => s.Garrison, _ => s.Name
        };
        var known = rows.OrderBy(s => Key(s) == null);
        return (Descending ? known.ThenByDescending(Key) : known.ThenBy(Key))
            .ThenBy(s => s.Name).ThenBy(s => s.Code).ToList();
    }
}

static class SettlementText
{
    public static string Troops(Settlement s) => s.Kind == "Village" ? "Defenders" : "Garrison";

    public static (string Title, string Text) News(Transfer[] changes)
    {
        int gained = changes.Count(c => c.To == "trp_player"), lost = changes.Count(c => c.From == "trp_player");
        if (gained + lost > 1) {
            string line = gained == 0 ? $"We no longer hold {Count(lost, "fief")}." :
                lost == 0 ? $"We hold {Count(gained, "new fief")}." :
                $"We hold {Count(gained, "new fief")} and have lost {Count(lost, "fief")}.";
            return (lost == 0 ? $"{Digits(gained)} new fiefs" : "Our fiefs", line);
        }
        var first = changes.OrderByDescending(c => c.From == "trp_player" || c.To == "trp_player")
            .ThenByDescending(c => c.Kingdom != null)
            .ThenByDescending(c => c.Kind == "Town").ThenByDescending(c => c.Kind == "Castle").First();
        if (first.To == "trp_player") return ($"We now hold {first.Name}", $"We now hold {first.Name}.");
        if (first.From == "trp_player") return ($"We no longer hold {first.Name}", $"We no longer hold {first.Name}.");
        if (first.Kingdom != null) {
            string control = first.Kingdom.StartsWith("Kingdom of ", StringComparison.Ordinal)
                ? "the " + first.Kingdom : first.Kingdom;
            var towns = changes.Where(c => c.Kind == "Town" && c.Kingdom != null).ToArray();
            string title = towns.Length switch {
                0 => $"{first.Name} changed kingdoms",
                1 => $"{towns[0].Name} changed kingdoms",
                2 => $"{towns[0].Name} and {towns[1].Name} changed kingdoms",
                _ => $"New rule in {towns[0].Name} and {Digits(towns.Length - 1)} other towns"
            };
            int total = changes.Count(c => c.Kingdom != null);
            string news = total == 1 ? $"{first.Name} is now under the rule of {control}." :
                $"{Count(total, "settlement")} changed kingdoms. {first.Name} is now under the rule of {control}.";
            return (title, news);
        }
        var headline = first.To != null ? $"A new holder for {first.Name}" :
            first.Holder == "Unassigned" ? $"{first.Name} is unassigned" : $"The holder of {first.Name}";
        return (headline, first.To != null ? $"{first.Holder} now holds {first.Name}."
            : first.Holder == "Unassigned" ? $"{first.Name} is now unassigned."
            : $"{first.Name} has no confirmed holder.");
    }

    public static string Span(string day, string time, string end, string until) =>
        $"{Date(day)}   {time} – {(day == end ? "" : Date(end) + "   ")}{until}";

    public static List<string> Changes(Settlement old, Settlement now)
    {
        var lines = new List<string>();
        if (now.Code != old.Code || now.Kind != old.Kind) return lines;
        if (now.KingdomChanged(old)) lines.Add($"Kingdom   {old.Kingdom} → {now.Kingdom}");
        if (now.OwnerChanged(old)) lines.Add($"Owner   {old.Owner} → {now.Owner}");
        if (now.BoundCode != null && old.BoundCode != null && old.BoundCode != now.BoundCode)
            lines.Add($"Bound to   {old.BoundName} → {now.BoundName}");
        if (old.Status != null && now.Status != null && now.Status != old.Status)
            lines.Add($"{old.Status} → {now.Status}");
        void Compare(string label, long? a, long? b)
        {
            if (a != null && b != null && a != b) lines.Add($"{label}   {Digits(a.Value)} → {Digits(b.Value)}");
        }
        Compare("Prosperity", old.Prosperity, now.Prosperity);
        Compare("Relation", old.Relation, now.Relation);
        Compare(Troops(now), old.Garrison, now.Garrison);
        Compare("Prisoners", old.Prisoners, now.Prisoners);
        if (old.Improvements is { } before && now.Improvements is { } after) {
            foreach (string item in after.Except(before)) lines.Add($"{item} now listed");
            foreach (string item in before.Except(after)) lines.Add($"{item} no longer listed");
        }
        return lines;
    }
}
