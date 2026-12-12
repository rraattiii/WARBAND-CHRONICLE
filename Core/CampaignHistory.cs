sealed class CampaignHistory(HistoryStore store)
{
    // Follow the chosen chain, never the next save in import order or a sibling branch.
    public static IEnumerable<SnapshotInfo> Tips(List<SnapshotInfo> rows)
    {
        var parents = rows.Select(s => s.ParentId).OfType<long>().ToHashSet();
        return rows.Where(s => !parents.Contains(s.Id));
    }

    public static List<long> Lineage(List<SnapshotInfo> rows, long? tip)
    {
        var parents = rows.ToDictionary(s => s.Id, s => s.ParentId);
        if (tip is null) {
            var branches = Tips(rows).Select(s => s.Id).ToArray();
            if (branches.Length != 1)
                throw new ArgumentException($"Choose --tip ID. Available branch tips: {string.Join(", ", branches)}.");
            tip = branches[0];
        }
        var path = new List<long>();
        while (tip is long id) {
            if (path.Count >= parents.Count && parents.ContainsKey(id))
                throw new InvalidDataException("Circular campaign ancestry.");
            if (!parents.TryGetValue(id, out tip))
                throw new ArgumentException($"Snapshot {id} does not belong to this campaign.");
            path.Add(id);
        }
        path.Reverse();
        return path;
    }

    private static object Describe(Snapshot snapshot) => new {
        snapshot.Info,
        snapshot.Character,
        snapshot.Stores,
        progress = ExperienceProgress.At(snapshot.Info.Level, snapshot.Info.Experience),
        snapshot.Stacks,
        questStates = snapshot.QuestStates.Where(q => q.Progression != 0 || q.Notes.Count != 0)
    };

    public object Summary(string label, long? tip)
    {
        var rows = store.Snapshots(label);
        var path = Lineage(rows, tip);
        var byId = rows.ToDictionary(s => s.Id);
        var treasury = Treasury.From(path.Select(id => byId[id]));
        return new { campaign = label, snapshotCount = path.Count, latest = Describe(store.Get(path[^1])), treasury };
    }

    public object History(string label, long? tip)
    {
        var path = Lineage(store.Snapshots(label), tip);
        var previous = store.Get(path[0]);
        var initial = Describe(previous);
        var changes = new List<object>();
        foreach (long id in path.Skip(1)) {
            var current = store.Get(id);
            changes.Add(SnapshotChanges.Between(previous, current, "forward"));
            previous = current;
        }
        return new { campaign = label, tipId = path[^1], initial, changes };
    }

    public object Compare(long from, long to)
    {
        var a = store.Get(from);
        var b = store.Get(to);
        if (a.Info.Campaign != b.Info.Campaign)
            throw new ArgumentException("Choose two snapshots of the same campaign.");
        var rows = store.Snapshots(a.Info.Campaign);
        string relation = from == to ? "identical"
            : Lineage(rows, to).Contains(from) ? "forward"
            : Lineage(rows, from).Contains(to) ? "reverse"
            : "separateBranches";
        return SnapshotChanges.Between(a, b, relation);
    }
}
