using System.Globalization;

namespace WarbandChronicle;

record Journal(string? Label, List<CampaignInfo> Campaigns, List<SnapshotInfo> Rows,
               SnapshotInfo[] Tips, Entry[] Entries)
{
    public static ImportResult Import(string? profile, string campaign, string path, string native,
                                      long? parentId, bool create, bool reprocess = false)
    {
        var save = SaveParser.Read(path, native, out var hash);
        using var store = new HistoryStore(profile);
        return store.Import(campaign, save, hash, parentId, !create && parentId == null && !reprocess, create, reprocess);
    }

    public static Journal Read(string? profile, string? label = null, long? tip = null)
    {
        using var store = new HistoryStore(profile);
        var campaigns = store.Campaigns();
        if (label == null && campaigns.Count == 1)
            label = campaigns[0].Campaign;
        if (label == null)
            return new(null, campaigns, [], [], []);

        var rows = store.Snapshots(label);
        var tips = CampaignHistory.Tips(rows).Reverse().ToArray();
        if (tip == null && tips.Length > 1)
            return new(label, campaigns, rows, tips, []);

        var path = CampaignHistory.Lineage(rows, tip);
        var entries = new List<Entry>();
        Snapshot? parent = null;
        foreach (long id in path) {
            var current = store.Get(id);
            entries.Add(new Entry(current, parent));
            parent = current;
        }
        return new(label, campaigns, rows, tips, entries.ToArray());
    }
}

sealed class Entry(Snapshot save, Snapshot? parent)
{
    public Snapshot Save { get; } = save;
    public Snapshot? Parent { get; } = parent;
    public SnapshotInfo Info => Save.Info;
    public List<CharacterChange> Progression { get; } = parent == null ? [] :
        SnapshotChanges.Character(parent, save);
    public StackChange[] Troops { get; } = parent == null ? [] :
        SnapshotChanges.Roster(parent.Stacks, save.Stacks).ToArray();
    public QuestChange[] Quests { get; } = parent == null ? [] :
        SnapshotChanges.Quests(parent.QuestStates, save.QuestStates, true).ToArray();

    public static string Date(SnapshotInfo info)
    {
        // The game calendar permits leap days that Gregorian DateTime would reject.
        var parts = info.CampaignDate.Split('-');
        string month = CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(int.Parse(parts[1]));
        return $"{int.Parse(parts[2])} {month}, {parts[0]}";
    }

    public static string Choice(SnapshotInfo s) =>
        $"#{s.Id}   {Date(s)}   {s.CampaignTime}    ·    Party {s.MemberCount}/{s.PartyLimit}    ·    {s.Gold} denars";

    public static string Name(string title) => title.Trim().TrimEnd('.');
    public static string Coins(long n) => n == 1 ? "1 denar" : $"{n} denars";
    public static string Number(long n) => n is >= 1 and <= 12
        ? new[] { "", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Eleven", "Twelve" }[n]
        : n.ToString();
    public static string TroopName(StackChange s) =>
        s.Name.EndsWith(" Recruit", StringComparison.Ordinal) && Math.Abs(s.Count.Delta) > 1 ? s.Name + "s" : s.Name;

    public string Heading {
        get {
            if (Parent == null) return "First entry";
            if (Quests.Any(q => q.Transition == "activated")) return "A new quest";
            if (Quests.Any(q => q.Transition == "completedSuccessfully")) return "Quest completed";
            if (Quests.Any(q => q.Transition == "failed")) return "Quest failed";
            var members = Troops.Where(t => !t.IsPrisoner && t.Count.Delta != 0).ToArray();
            if (members is [{ Count.Delta: > 0 } added] && added.Name.EndsWith(" Recruit", StringComparison.Ordinal))
                return $"{Number(added.Count.Delta)} new recruit{(added.Count.Delta == 1 ? "" : "s")}";
            if (Troops.Length > 0) return "A changed company";
            if (Info.Level != Parent.Info.Level) return "A change of level";
            if (Quests.Length > 0) return "Quest progress";
            if (Info.Gold != Parent.Info.Gold) return "The treasury";
            if (Save.Politics is { Length: > 0 }) return "News of the realm";
            return "Campaign record";
        }
    }

    public string Summary()
    {
        if (Parent == null) {
            string party = Info.MemberCount == 1 ? $"{Info.Player} travels alone." :
                $"{Info.Player} leads a party of {Info.MemberCount}.";
            int active = Save.QuestStates.Count(q => q.State == "active");
            return party + (active == 1 ? " One quest is active." : $" {active} active quests.");
        }

        var before = Parent.Info;
        var lines = new List<string>();
        foreach (var q in Quests.Where(q => q.Transition is "completedSuccessfully" or "failed"))
            lines.Add($"{Name(q.Title)} {(q.Transition == "failed" ? "was marked as failed" : "ended successfully")}.");
        int starts = Quests.Count(q => q.Transition == "activated");
        if (starts > 0)
            lines.Add(starts == 1 ? "A new objective is recorded in the journal." : $"{starts} quests became active.");
        if (Troops.Where(t => !t.IsPrisoner && t.Count.Delta != 0).ToArray() is [{ Count.Delta: > 0 } added])
            lines.Add($"{Number(added.Count.Delta)} {TroopName(added)} joined the company.");
        else if (Troops.Length > 0)
            lines.Add("The company roll changed.");
        var gold = Info.Gold - before.Gold;
        var wages = Info.WeeklyWages - before.WeeklyWages;
        if (gold != 0)
            lines.Add($"The treasury {(gold < 0 ? "fell" : "rose")} by {Coins(Math.Abs(gold))}.");
        if (wages != 0)
            lines.Add($"Weekly wages {(wages < 0 ? "fell" : "rose")} to {Coins(Info.WeeklyWages)}.");
        if (Info.Experience != before.Experience)
            lines.Add($"Experience changed from {before.Experience} to {Info.Experience} XP.");
        if (Save.Politics is { Length: > 0 } changes) {
            lines.Add(changes[0].Text);
            if (changes.Length > 1)
                lines.Add($"See Realm for {changes.Length - 1} further political {(changes.Length == 2 ? "change" : "changes")}.");
        }
        return lines.Count == 0 ? $"The company was recorded again at {Info.CampaignTime}." : string.Join(" ", lines);
    }
}
