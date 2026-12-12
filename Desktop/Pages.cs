using Avalonia;
using Avalonia.Controls;
using static WarbandChronicle.Ink;
using static WarbandChronicle.Entry;

namespace WarbandChronicle;

static class Pages
{
    public static Control Render(Entry[] entries, int index, int tab, double titleSize,
                                 int section, Action<int> choose)
    {
        var entry = entries[index];
        var page = new StackPanel();
        var s = entry.Info;
        page.Children.Add(Caps($"{Date(s)}   ✦   {s.CampaignTime}"));
        if (tab == 1) {
            CharacterPage.Draw(page, entries, index, titleSize, section, choose);
            return page;
        }
        if (tab == 3) {
            TreasuryPage.Draw(page, entries, index, titleSize, section, choose);
            return page;
        }
        string title = tab switch { 2 => "Company roll", 4 => "Quest journal", _ => entry.Heading };
        page.Children.Add(Heading(title, titleSize));
        switch (tab) {
            case 2: Army(page, entry); break;
            case 4: Quests(page, entries, index); break;
            default: Chronicle(page, entry); break;
        }
        return page;
    }

    static void Chronicle(StackPanel page, Entry entry)
    {
        var s = entry.Info;
        page.Children.Add(Text(entry.Summary(), 22));
        if (entry.Parent == null) {
            page.Children.Add(Flourish());
            page.Children.Add(Table(["First recorded save", "Amount"], [
                ["Treasury", Coins(s.Gold)], ["Party", $"{s.MemberCount} / {s.PartyLimit}"],
                ["Weekly wages", Coins(s.WeeklyWages)], ["Prisoners", $"{s.PrisonerCount}"]
            ]));
            return;
        }

        var a = entry.Parent.Info;
        foreach (var q in entry.Quests.Where(q => q.Transition is not ("completedSuccessfully" or "failed"))) {
            var quest = entry.Save.QuestStates[q.QuestId];
            page.Children.Add(QuestCard(quest, null));
        }
        if (entry.Quests.Length > 0 && entry.Troops.Length == 0 && a.MemberCount == s.MemberCount &&
            a.PartyLimit == s.PartyLimit && a.Gold == s.Gold && a.Experience == s.Experience &&
            a.PrisonerCount == s.PrisonerCount && a.WeeklyWages == s.WeeklyWages) {
            var totals = Text($"Unchanged since {a.CampaignTime}    ·    {Coins(s.Gold)}, {s.MemberCount} in the party, {s.Experience} XP.", 17);
            totals.Margin = new Thickness(0, 16, 0, 0);
            page.Children.Add(totals);
            return;
        }

        static string Diff(long n) => n.ToString("+0;−0;0");
        var rows = new List<string[]> {
            new[] {"Party size", $"{a.MemberCount} / {a.PartyLimit}", $"{s.MemberCount} / {s.PartyLimit}", Diff(s.MemberCount - a.MemberCount)}
        };
        void Row(string key, long old, long now) => rows.Add([key, $"{old}", $"{now}", Diff(now - old)]);
        foreach (var change in entry.Troops) {
            string name = TroopName(change) + (change.IsPrisoner ? " (prisoner)" : "");
            if (change.Count.Delta != 0) Row(name, change.Count.Before, change.Count.After);
            if (change.Wounded.Delta != 0) Row(name + " wounded", change.Wounded.Before, change.Wounded.After);
        }
        Row("Treasury", a.Gold, s.Gold);
        Row("Weekly wages", a.WeeklyWages, s.WeeklyWages);
        if (a.Level != s.Level) Row("Level", a.Level, s.Level);
        if (a.Experience != s.Experience) Row("Experience", a.Experience, s.Experience);
        if (a.PrisonerCount != s.PrisonerCount) Row("Prisoners", a.PrisonerCount, s.PrisonerCount);
        page.Children.Add(Flourish());
        string Stamp(SnapshotInfo i) => a.CampaignDate == s.CampaignDate ? i.CampaignTime : $"{i.CampaignDate}\n{i.CampaignTime}";
        page.Children.Add(Table(["Company ledger", Stamp(a), Stamp(s), "Change"], rows));
    }

    static void Army(StackPanel page, Entry entry)
    {
        var s = entry.Info;
        string prisoners = s.PrisonerCount switch { 0 => "No prisoners", 1 => "1 prisoner", _ => $"{s.PrisonerCount} prisoners" };
        page.Children.Add(Text($"{s.MemberCount} of {s.PartyLimit} places filled    ·    {prisoners}", 22));
        page.Children.Add(Flourish());
        static string Label(TroopStack t) => t.Name + (t.RawWounded == 0 ? "" : $" ({t.RawWounded} wounded)");
        var paid = entry.Save.Stacks.Where(t => !t.IsPrisoner)
            .Select(t => new[] { Label(t), t.Count.ToString(), Coins(t.WeeklyWages) });
        page.Children.Add(Table(["Name", "Count", "Weekly pay"],
            paid.Append(["Total", s.MemberCount.ToString(), Coins(s.WeeklyWages)])));
        if (s.PrisonerCount > 0) {
            page.Children.Add(Flourish());
            page.Children.Add(Table(["Prisoners", "Count"], entry.Save.Stacks.Where(t => t.IsPrisoner)
                .Select(t => new[] { Label(t), t.Count.ToString() })));
        }
    }

    static void Quests(StackPanel page, Entry[] entries, int index)
    {
        var records = entries[index].Save.QuestStates
            .Where(q => q.State is "active" or "completedSuccessfully" or "failed" or "finished" or "concluded" or "conflicting")
            .OrderByDescending(q => q.State == "active").ToArray();
        if (records.Length == 0) page.Children.Add(Text("No active or finished quests are recorded here."));
        foreach (var q in records) {
            // Only recover a note from the immediately preceding active run of the same quest.
            string? previous = null;
            if (q.Finished && q.Objective == null) {
                for (int i = index - 1; i >= 0; i--) {
                    var old = entries[i].Save.QuestStates[q.QuestId];
                    if (old.Id != q.Id || (old.State != "active" && old.State != q.State)) break;
                    if (old.Objective != null) { previous = old.Objective; break; }
                }
            }
            page.Children.Add(QuestCard(q, previous));
        }
    }

    static Border QuestCard(Quest quest, string? previous)
    {
        string state = quest.State switch {
            "completedSuccessfully" => "Completed", "finished" or "concluded" => "Finished · outcome unknown",
            "conflicting" => "Conflicting records", "unmarked" or "unknown" => "Status unknown", _ => quest.State
        };
        var body = new StackPanel();
        body.Children.Add(Caps(state, Blue));
        body.Children.Add(Text(Name(quest.Title), 21, Wine, true));
        var objective = Text(quest.Objective ?? (previous == null ? "No objective is recorded in this save." :
            $"Earlier objective — {previous}"), 18);
        objective.Margin = new Thickness(0, 6);
        body.Children.Add(objective);
        return new Border { Child = body, Padding = new Thickness(0, 16), BorderBrush = Hairline,
            BorderThickness = new Thickness(0, 0, 0, 1) };
    }
}
