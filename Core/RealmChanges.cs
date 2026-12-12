record RealmChange(string Kind, string Text, int Faction, int? Other = null)
{
    // Compare observations only along one verified parent edge. Never bridge a missing save.
    public static List<RealmChange> Between(RealmState before, RealmState now, long elapsedTicks)
    {
        var changes = new List<RealmChange>();
        bool Known(int id) => now.Find(id) is { } k && before.Find(id)?.Code == k.Code;
        foreach (var p in now.ActivePairs) {
            if (!Known(p.A) || !Known(p.B) || before.Pair(p.A, p.B) is not { Active: true } old ||
                old.Status == "Unknown" || p.Status == "Unknown" || old.Status == p.Status) continue;
            string names = $"{now.Find(p.A)!.Name} and {now.Find(p.B)!.Name}";
            void Add(string kind, string text) => changes.Add(new(kind, $"{names} {text}.", p.A, p.B));
            if (p.Status == "War") {
                Add("warBegan", old.Status == "Truce" ? "went from truce to war" : "went from peace to war");
                continue;
            }
            if (old.Status == "War") Add("peaceEstablished", "are no longer at war");
            if (p.Status == "Truce") Add("truceBegan", "now have a truce");
            else if (old.Status == "Truce") {
                // A cleared counter alone cannot distinguish expiry from an early end.
                long days = Math.Max(old.Forward.TruceDays!.Value, old.Reverse.TruceDays!.Value);
                if (elapsedTicks / (24 * (long)NativeReader.TicksPerHour) >= days)
                    Add("truceExpired", "are at peace with the recorded truce period elapsed");
                else Add("truceEnded", "are at peace with no remaining truce recorded");
            }
        }

        foreach (var k in now.Kingdoms.Where(k => Known(k.Id))) {
            var old = before.Find(k.Id)!;
            if (old.Active == false && k.Active == true) {
                changes.Add(now.PlayerRules(k)
                    ? new("playerKingdomAppeared", $"The player’s kingdom appeared as {k.Name}.", k.Id)
                    : new("kingdomActive", $"{k.Name} became active.", k.Id));
            }
            if (old.Active == true && k.Active == false)
                changes.Add(new("kingdomInactive", $"{k.Name} became inactive ({k.Status.ToLowerInvariant()}).", k.Id));
            if (old.Name != k.Name && old.Name.Length > 0 && k.Name.Length > 0)
                changes.Add(new("renamed", $"{old.Name} is now named {k.Name}.", k.Id));

            void Office(string title, string kind, long? former, long? current)
            {
                if (former != current && before.Office(old, former) is string from && now.Office(k, current) is string to)
                    changes.Add(new(kind, $"{k.Name} · {title} changed from {from} to {to}.", k.Id));
            }
            Office("Ruler", "leaderChanged", old.Leader, k.Leader);
            Office("Marshal", "marshalChanged", old.Marshal, k.Marshal);
        }

        if (before.PlayerFaction is int a && now.PlayerFaction is int b && a != b &&
            (a == 0 || Known(a)) && (b == 0 || Known(b)))
            changes.Add(new("playerFactionChanged", $"Player allegiance changed from {before.Affiliation} to {now.Affiliation}.", a, b));

        var previous = before.Members.ToDictionary(m => m.TroopId);
        foreach (var m in now.Members.Where(m => m.Active == true)) {
            if (!previous.TryGetValue(m.TroopId, out var old) || old.Active != true || m.Code != old.Code ||
                m.FactionId == old.FactionId || !Known(m.FactionId) || !Known(old.FactionId)) continue;
            changes.Add(new("allegianceChanged",
                $"{m.Name} moved from {before.Find(old.FactionId)!.Name} to {now.Find(m.FactionId)!.Name}.",
                old.FactionId, m.FactionId));
        }
        return changes;
    }
}
