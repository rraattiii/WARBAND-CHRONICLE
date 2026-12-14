using static WarbandChronicle.JournalText;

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
        var campaigns = store.Campaigns().Where(c => !store.Archived(c.Campaign)).ToList();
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

    static bool Incomplete(CharacterStats? c) =>
        c is not { Skills: not null, Renown: not null, Honour: not null, RightToRule: not null };
    public bool PartialProgress => Incomplete(Save.Character) || Incomplete(Parent?.Character);

    public static string Date(SnapshotInfo info) => JournalText.Date(info.CampaignDate);
    public static string Choice(SnapshotInfo s) =>
        $"{s.Player}   ·   {Date(s)} at {s.CampaignTime}   ·   Level {s.Level}   ·   Party {Digits(s.MemberCount)}/{Digits(s.PartyLimit)}   ·   {Coins(s.Gold)}";

    static string QuestTitle(string title)
    {
        string stop = title.EndsWith('.') || title.EndsWith('!') || title.EndsWith('?') ? "" : ".";
        return $"“{title}”{stop}";
    }

    (string Title, string Text)? note;
    (string Title, string Text) Note => note ??= Describe();
    public string Heading => Note.Title;
    public string Summary() => Note.Text;

    // Realm stores the end of a war and the start of its truce separately.
    // The journal can convey both with the more specific truce entry.
    public int PoliticalLead => Save.Politics is [{ Kind: "peaceEstablished" } peace, { Kind: "truceBegan" } truce, ..]
        && peace.Faction == truce.Faction && peace.Other == truce.Other ? 1 : 0;

    (string, string) Describe()
    {
        if (Parent == null) {
            var active = Save.QuestStates.Where(q => q.State == "active").ToArray();
            string tasks = active switch {
                [] => "We have no active quests.",
                [var task] => $"Our task is {QuestTitle(task.Title)}",
                _ => $"We have {Number(active.Length)} quests in hand."
            };
            return ("The first record", $"Our company numbers {Number(Info.MemberCount)}. {tasks}");
        }

        if (Save.Transfers is { Length: > 0 } deeds && Parent.Transfers != null)
            return SettlementText.News(deeds);

        // A save records the result, not the cause. Leave the other figures in the ledger.
        var (title, text) = Company();
        if (Save.Politics is not { Length: > 0 } changes || Parent.Politics == null)
            return (title, text);
        var first = changes[0];
        string news = Politics(changes[PoliticalLead]);
        if (Quests.Length > 0 || Troops.Length > 0) return (title, $"{text} {news}");
        string heading = first.Kind switch {
            "warBegan" => "A new war",
            // An end to war may also be the start of a truce.
            "peaceEstablished" => "End of a war",
            "truceBegan" => "A truce",
            "truceEnded" or "truceExpired" => "End of a truce",
            "leaderChanged" => "A change of ruler",
            "marshalChanged" => "The marshal’s post",
            "allegianceChanged" or "playerFactionChanged" => "A change of allegiance",
            "playerKingdomAppeared" => "Our kingdom",
            _ => "News of the realm"
        };
        return (heading, news);
    }

    (string, string) Company()
    {
        var before = Parent!.Info;
        var outcomes = Quests.Where(q => q.Transition is "completedSuccessfully" or "failed").ToArray();
        if (outcomes is [var quest]) {
            string task = QuestTitle(quest.Title);
            return quest.Transition == "failed"
                ? ("Quest failed", $"We failed {task}")
                : ("Quest completed", $"We completed {task}");
        }
        if (outcomes.Length > 1) {
            int done = outcomes.Count(q => q.Transition == "completedSuccessfully");
            string result = done == 0 ? $"We failed {Number(outcomes.Length)} quests."
                : done == outcomes.Length ? $"We completed {Number(done)} quests."
                : $"We completed {Number(done)} {(done == 1 ? "quest" : "quests")} and failed {Number(outcomes.Length - done)}.";
            return ("Quest results", result);
        }
        int starts = Quests.Count(q => q.Transition == "activated");
        if (starts > 0) {
            int active = Save.QuestStates.Count(q => q.State == "active");
            return (starts == 1 ? "A new quest" : "New quests",
                $"We now have {Number(active)} {(active == 1 ? "quest" : "quests")} in hand.");
        }

        long growth = Info.MemberCount - before.MemberCount;
        var ranks = Troops.Where(t => !t.IsPrisoner && t.Count.Delta != 0).ToArray();
        // Only use the rank "recruit" when that rank itself increased. Upgrades,
        // exchanges, returning companions and prisoner changes are not recruitment evidence.
        if (growth > 0 && ranks is [var added] && added.Count.Delta == growth &&
            added.Name.EndsWith(" Recruit", StringComparison.Ordinal)) {
            string rank = added.Name[..^"Recruit".Length] + (growth == 1 ? "recruit" : "recruits");
            string number = Number(growth);
            string line = added.Count.Before == 0
                ? $"{Initial(number)} {rank} {(growth == 1 ? "is" : "are")} in our ranks."
                : $"We have {number} more {rank}.";
            if (Save.Politics is not { Length: > 0 })
                line += $" Our company now numbers {Digits(Info.MemberCount)}.";
            return ($"{Initial(number)} new {(growth == 1 ? "recruit" : "recruits")}", line);
        }
        if (growth > 0) return ("A larger company", $"Our company has grown to {Digits(Info.MemberCount)}.");
        if (growth < 0) return ("A smaller company",
            $"We have {Number(-growth)} fewer {(growth == -1 ? "soldier" : "soldiers")} in the ranks.");
        if (ranks.Length != 0) return ("Changes in the ranks", $"Our company still numbers {Digits(Info.MemberCount)}.");
        if (Info.PrisonerCount != before.PrisonerCount)
            return ("Prisoners", Info.PrisonerCount == 0 ? "We have no prisoners left."
                : $"We now hold {Count(Info.PrisonerCount, "prisoner")}.");
        if (Troops.Any(t => t.Count.Delta != 0)) return ("Prisoners", "The list of prisoners has changed.");
        if (Troops.Length > 0) return ("The wounded", "The roll of the wounded has changed.");
        if (Quests.Length > 0) return ("Quest journal", "Our quest journal has changed.");
        if (Info.Level != before.Level) return ("A change of level", $"{Info.Player} is now level {Digits(Info.Level)}.");
        if (Info.Gold != before.Gold) return ("The treasury", $"Our treasury now holds {Coins(Info.Gold)}.");
        if (Info.WeeklyWages != before.WeeklyWages)
            return ("Weekly wages", $"The company costs {Coins(Info.WeeklyWages)} a week.");
        if (Info.Experience != before.Experience)
            return ("Experience", $"{Info.Player} now has {Digits(Info.Experience)} XP.");
        if (Progression.Count > 0) {
            var item = Progression[0];
            return ("Character progress", $"{Info.Player}’s {item.Name} is now {Digits(item.Value.After)}.");
        }
        if (Info.PartyLimit != before.PartyLimit)
            return ("Company size", $"Our company can now number up to {Digits(Info.PartyLimit)}.");
        if (PartialProgress || Save.Politics == null || Parent.Politics == null)
            return ("The company roll", "We have only a partial record for comparison.");
        return ("The company roll", "Nothing of note in the ledger since our last entry.");
    }
}
