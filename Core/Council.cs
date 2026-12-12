record Estate(Noble Lord, Settlement[] Lands, Noble? Before, Settlement[]? Earlier)
{
    public int Of(string kind) => Lands.Count(s => s.Kind == kind);
    public long? Change => Lord.Relation - Before?.Relation;
    public bool Changed => Before?.FactionId != null && Lord.FactionId != null && Before.FactionId != Lord.FactionId;
}

record Council(Kingdom Realm, Estate[] Vassals, Settlement[] Territory, Settlement[] Personal,
               Settlement[] Unassigned, string[] Changes, bool Uncertain)
{
    public static Council Build(Kingdom realm, Register current, Settlement[] sites, Register? prior, Settlement[]? old)
    {
        static bool Serving(Noble n, Kingdom k) => n.Active == true && n.FactionId == k.Id
            && n.Ruler == false && n.TroopId != k.Leader;
        static Settlement[] Held(Settlement[] places, Noble n) =>
            places.Where(p => p.Lord == n.TroopId && p.OwnerCode == n.Id).ToArray();
        var former = prior?.Rows.ToDictionary(r => (r.Noble.TroopId, r.Noble.Id), r => r.Noble);
        var estates = current.Rows.Select(row => {
            var n = row.Noble;
            var previous = former?.GetValueOrDefault((n.TroopId, n.Id));
            return new Estate(n, Held(sites, n), previous, previous == null || old == null ? null : Held(old, previous));
        }).ToArray();
        var territory = sites.Where(s => s.FactionId == realm.Id).ToArray();
        var changes = new List<string>();
        var earlier = old?.ToDictionary(p => p.Code);
        foreach (var estate in estates) {
            var n = estate.Lord;
            if (estate.Before is not {} was) continue;
            bool serves = Serving(n, realm);
            if (!serves && !Serving(was, realm)) continue;
            if (estate.Changed)
                changes.Add($"{n.Name} · {was.Faction ?? "Unknown"} → {n.Faction ?? "Unknown"}");
            if (estate.Change is long delta and not 0)
                changes.Add($"{n.Name} · relation {delta:+0;-0} to {n.Relation}");
            if (estate.Earlier == null || earlier == null) continue;
            var gains = estate.Lands.Where(s => earlier.TryGetValue(s.Code, out var a) && s.OwnerChanged(a)).ToArray();
            var losses = estate.Earlier.Where(a => sites.Any(s => s.Code == a.Code && s.OwnerChanged(a))).ToArray();
            if (gains.Length > 0)
                changes.Add($"{n.Name} · now holds {string.Join(", ", gains.Select(s => s.Name))}" +
                    (estate.Earlier.Length == 0 && old!.All(p => p.Ownership != "Unknown") ? " (previously landless)" : ""));
            if (losses.Length > 0)
                changes.Add($"{n.Name} · no longer holds {string.Join(", ", losses.Select(s => s.Name))}");
        }
        var open = territory.Where(s => s.Ownership == "Unassigned").ToArray();
        foreach (var s in open)
            if (earlier?.GetValueOrDefault(s.Code) is {} a && s.OwnerChanged(a)) changes.Add($"{s.Name} is now unassigned.");
        return new(realm, estates.Where(e => Serving(e.Lord, realm)).ToArray(), territory,
            sites.Where(s => s.Lord == 0).ToArray(), open, changes.ToArray(), sites.Any(s => s.Ownership == "Unknown"));
    }
}
