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
        static bool Ours(Transfer c) => c.To == "trp_player" || c.From == "trp_player";
        var personal = changes.Where(Ours).ToArray();
        var rule = changes.Where(c => c.Kingdom != null).OrderByDescending(Ours)
            .ThenByDescending(c => c.Kind == "Town").ThenByDescending(c => c.Kind == "Castle").ToArray();
        // A single transfer can change both records. Count it once, and
        // describe changes of holder outside that group in their own right.
        bool shared = rule.Length > 1 && rule.All(c => c.Holder != null);
        var holdings = changes.Where(c => !Ours(c) && c.Holder != null && (!shared || c.Kingdom == null)).ToArray();
        var lines = new List<string>();
        string? title = null;
        if (personal is [var fief] && fief.Kingdom != null) {
            title = fief.To == "trp_player" ? $"We now hold {fief.Name}" : $"We no longer hold {fief.Name}";
        } else if (personal.Length != 0) {
            title = "Our fiefs";
            int gained = personal.Count(c => c.To == "trp_player"), lost = personal.Length - gained;
            if (personal is [var place])
                lines.Add(gained == 1 ? $"We now hold {place.Name}." : $"We no longer hold {place.Name}.");
            else {
                if (gained > 0) lines.Add($"We hold {Number(gained)} new {(gained == 1 ? "fief" : "fiefs")}.");
                if (lost > 0) lines.Add($"We no longer hold {Number(lost)} {(lost == 1 ? "fief" : "fiefs")}.");
            }
        }
        if (rule.Length > 0) {
            var first = rule[0];
            title ??= first.Kind == "Castle" ? $"New rule at {first.Name}" : $"{first.Name} changed kingdoms";
            int named = 1;
            if (personal.Length == 1 && Ours(first))
                lines.Add($"The {first.Kind.ToLowerInvariant()} came under the rule of {Country(first.Kingdom!)}.");
            else if (rule.Length > 1 && first.Kind == "Town" && rule[1].Kind == "Town" && first.Kingdom != rule[1].Kingdom) {
                lines.Add($"{first.Name} now belongs to {Country(first.Kingdom!)} and {rule[1].Name} to {Country(rule[1].Kingdom!)}.");
                named++;
            } else lines.Add($"{first.Name} now belongs to {Country(first.Kingdom!)}.");
            int other = rule.Length - named;
            if (other == 1) lines.Add($"{rule[named].Name} also changed allegiance.");
            else if (other > 1) lines.Add($"{Initial(Number(other))} other settlements changed allegiance.");
        }
        if (holdings.Length > 0) {
            var first = holdings[0];
            title ??= first.To != null ? $"A new holder for {first.Name}" : $"The holding at {first.Name}";
            lines.Add(Holder(first));
            int other = holdings.Length - 1;
            if (other > 0) lines.Add($"The register shows a change of holder at {Number(other)} other {(other == 1 ? "settlement" : "settlements")}.");
        }
        return (title ?? "The land register", lines.Count == 0 ? "The register is incomplete." : string.Join(" ", lines));
    }

    static string Country(string name) => name.StartsWith("Kingdom of ", StringComparison.Ordinal) ? "the " + name
        : name.StartsWith("The ", StringComparison.Ordinal) ? "the " + name[4..] : name;

    static string Holder(Transfer item) => item.To != null ? $"{item.Holder} now holds {item.Name}."
        : item.Holder == "Unassigned" ? $"{item.Name} is now unassigned."
        : $"{item.Name} has no confirmed holder.";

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
