using Avalonia;
using Avalonia.Controls;
using static WarbandChronicle.Ink;
using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

static class Pages
{
    public static Control Render(Entry[] entries, int index, int tab, double titleSize,
                                 int section, Action<int> choose)
    {
        var entry = entries[index];
        var page = new StackPanel { Margin = new Thickness(0,0,16,0) };
        var s = entry.Info;
        page.Children.Add(Caps($"{Entry.Date(s)}   ✦   {s.CampaignTime}"));
        if (tab == 1) {
            CharacterPage.Draw(page, entries, index, titleSize, section, choose);
            return page;
        }
        if (tab == 3) {
            TreasuryPage.Draw(page, entries, index, titleSize, section, choose);
            return page;
        }
        if (tab == 2) {
            page.Children.Add(Heading(section switch {
                1 => "Morale of the company", 2 => "Provisions", 3 => "Army history", _ => "Company roll"
            }, titleSize));
            page.Children.Add(Sections(["Company", "Morale", "Provisions", "History"], section, choose));
            page.Children.Add(Flourish());
            if (section == 0) Army(page, entry);
            else {
                if(section is 1 or 2) {
                    var explain=Link(Text("How morale and food estimates work  ›",18,Blue,true),"Morale and provisions",()=>{
                        if(TopLevel.GetTopLevel(page) is Window owner)Guide.Open(owner,Topic.Supplies);
                    });
                    page.Children.Add(explain);
                }
                ArmyLedger.Draw(page, entries[..(index + 1)], section);
            }
            return page;
        }
        string title = tab == 5 ? "Quest journal" : entry.Heading;
        page.Children.Add(Heading(title, titleSize));
        switch (tab) {
            case 5: Quests(page, entries, index); break;
            default: Chronicle(page, entry); break;
        }
        return page;
    }

    static void Chronicle(StackPanel page, Entry entry)
    {
        var s = entry.Info;
        page.Children.Add(Text(entry.Summary(), 22));
        if (entry.Save.Note is string note) {
            page.Children.Add(Caps("Personal note"));
            page.Children.Add(Text(note,19,Blue));
        }
        bool land = entry.Save.Transfers is { Length: > 0 } && entry.Parent?.Transfers != null;
        if (entry.Save.Politics is { Length: > 0 } changes && entry.Parent?.Politics != null) {
            int lead = entry.PoliticalLead;
            if (land) page.Children.Add(Text(Politics(changes[lead]), 18, Blue));
            if (changes.Length > lead + 1)
                page.Children.Add(Text($"See Realm for {Count(changes.Length - lead - 1, "other change")}.", 17, Blue));
        }
        if (entry.Parent == null) {
            page.Children.Add(Flourish());
            page.Children.Add(Table(["Company ledger", "First record"], [
                ["Treasury", Coins(s.Gold)], ["Party", $"{Digits(s.MemberCount)} / {Digits(s.PartyLimit)}"],
                ["Weekly wages", Coins(s.WeeklyWages)], ["Prisoners", Digits(s.PrisonerCount)]
            ]));
            return;
        }

        var a = entry.Parent.Info;
        // A single outcome is already named in the journal. Keep every title when several quests end.
        bool single = entry.Quests.Count(q => q.Transition is "completedSuccessfully" or "failed") == 1;
        foreach (var q in entry.Quests) {
            if (!land && single && q.Transition is ("completedSuccessfully" or "failed")) continue;
            var quest = entry.Save.QuestStates[q.QuestId];
            page.Children.Add(QuestCard(quest, quest.Finished && q.Before.State == "active" ? q.Before.Objective : null));
        }
        if (entry.Quests.Length > 0 && entry.Troops.Length == 0 && a.MemberCount == s.MemberCount &&
            a.PartyLimit == s.PartyLimit && a.Gold == s.Gold && a.Experience == s.Experience &&
            a.PrisonerCount == s.PrisonerCount && a.WeeklyWages == s.WeeklyWages && a.Level == s.Level) {
            var totals = Text($"As before    ·    {Coins(s.Gold)}    ·    Party {Digits(s.MemberCount)}    ·    {Digits(s.Experience)} XP", 17);
            totals.Margin = new Thickness(0, 16, 0, 0);
            page.Children.Add(totals);
            return;
        }

        var rows = new List<string[]> {
            new[] {"Party size", $"{Digits(a.MemberCount)} / {Digits(a.PartyLimit)}", $"{Digits(s.MemberCount)} / {Digits(s.PartyLimit)}", Signed(s.MemberCount - a.MemberCount)}
        };
        void Row(string key, long old, long now) => rows.Add([key, Digits(old), Digits(now), Signed(now - old)]);
        foreach (var change in entry.Troops) {
            string name = change.Name + (change.IsPrisoner ? " (prisoner)" : "");
            if (change.Count.Delta != 0) Row(name, change.Count.Before, change.Count.After);
            if (change.Wounded.Delta != 0) Row(name + " wounded", change.Wounded.Before, change.Wounded.After);
        }
        Row("Treasury", a.Gold, s.Gold);
        Row("Weekly wages", a.WeeklyWages, s.WeeklyWages);
        if (a.Level != s.Level) Row("Level", a.Level, s.Level);
        if (a.Experience != s.Experience) Row("Experience", a.Experience, s.Experience);
        if (a.PrisonerCount != s.PrisonerCount) Row("Prisoners", a.PrisonerCount, s.PrisonerCount);
        page.Children.Add(Flourish());
        string Stamp(SnapshotInfo i) => a.CampaignDate == s.CampaignDate ? i.CampaignTime : $"{Entry.Date(i)}\n{i.CampaignTime}";
        page.Children.Add(Table(["Company ledger", Stamp(a), Stamp(s), "Change"], rows, "36*,25*,25*,14*"));
    }

    static void Army(StackPanel page, Entry entry)
    {
        var s = entry.Info;
        string prisoners = s.PrisonerCount == 0 ? "No prisoners" : Count(s.PrisonerCount, "prisoner");
        page.Children.Add(Text($"Party {Digits(s.MemberCount)} / {Digits(s.PartyLimit)}    ·    {prisoners}", 22));
        page.Children.Add(Flourish());
        static string Label(TroopStack t) => t.Name + (t.RawWounded == 0 ? "" : $" ({Digits(t.RawWounded)} wounded)");
        var paid = entry.Save.Stacks.Where(t => !t.IsPrisoner)
            .Select(t => new[] { Label(t), Digits(t.Count), Coins(t.WeeklyWages) });
        page.Children.Add(Table(["Name", "Count", "Weekly pay"],
            paid.Append(["Total", Digits(s.MemberCount), Coins(s.WeeklyWages)])));
        if (s.PrisonerCount > 0) {
            page.Children.Add(Flourish());
            page.Children.Add(Table(["Prisoners", "Count"], entry.Save.Stacks.Where(t => t.IsPrisoner)
                .Select(t => new[] { Label(t), Digits(t.Count) })));
        }
    }

    static void Quests(StackPanel page, Entry[] entries, int index)
    {
        var records = entries[index].Save.QuestStates
            .Where(q => q.State is "active" or "completedSuccessfully" or "failed" or "finished" or "concluded" or "conflicting")
            .OrderByDescending(q => q.State == "active").ToArray();
        if (records.Length == 0) page.Children.Add(Text("No active or finished quests in this save."));
        foreach (var q in records) {
            // Only recover a note from the immediately preceding active run of the same quest.
            string? previous = null;
            if (q.Finished && q.Objective == null) {
                for (int i = index - 1; i >= 0; i--) {
                    var old = entries[i].Save.QuestStates.FirstOrDefault(x => x.QuestId == q.QuestId);
                    if (old == null || old.Id != q.Id || (old.State != "active" && old.State != q.State)) break;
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
            "conflicting" => "Conflicting outcomes", "active" => "Active", "failed" => "Failed", _ => "Status unknown"
        };
        var body = new StackPanel();
        body.Children.Add(Caps(state, Blue));
        body.Children.Add(Text(quest.Title, 21, Wine, true));
        var objective = Text(quest.Objective ?? (previous == null ? "No objective listed." :
            $"Earlier objective   ·   {previous}"), 18);
        objective.Margin = new Thickness(0, 6);
        body.Children.Add(objective);
        return new Border { Child = body, Padding = new Thickness(0, 16), BorderBrush = Hairline,
            BorderThickness = new Thickness(0, 0, 0, 1) };
    }
}
