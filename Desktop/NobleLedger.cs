using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using static WarbandChronicle.Ink;
using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

sealed partial class NobilityPage
{
    void Overview()
    {
        void Count(string label, int value, int sign)
        {
            var line = Grid("*,Auto");
            line.Margin = new Thickness(2, 3);
            line.Place(Text(label, 19, Tone(sign)));
            line.Place(Amount(Digits(value), Tone(sign)), 1);
            Body.Children.Add(line);
            Body.Children.Add(Rule());
        }
        Body.Children.Add(Caps("Relations with you"));
        Body.Children.Add(DoubleRule());
        Count("Positive", register.Positive, 1);
        Count("Neutral", register.Neutral, 0);
        Count("Negative", register.Negative, -1);
        Count("Unknown", register.Unknown, 0);
        Body.Children.Add(Flourish());
        Body.Children.Add(Caps("Largest changes so far"));
        void ExtremeLine(string label, Extreme? e)
        {
            if (e == null) return;
            string whom = e.Ties == 1 ? $"{e.Name}   ·   Save #{e.SnapshotId}" : $"{Digits(e.Ties)} changes of this size";
            Body.Children.Add(Text($"{label}   {Signed(e.Change)}     {whom}", 18, Tone(e.Change), true));
        }
        ExtremeLine("Improvement", register.Improvement);
        ExtremeLine("Decline", register.Decline);
        if (register.Improvement == null && register.Decline == null) {
            Body.Children.Add(Text(snapshot.ParentId == null ? "There is no earlier save on this timeline." :
                "No changes in standing recorded.", 18));
        }
        Body.Children.Add(Text("Personality and honour can affect relations. A dash means the figure is unknown.", 17, Blue));
    }

    async Task Detail(int troop, string code, int version)
    {
        try {
            long id = snapshot.Id;
            var (history, lands) = await Task.Run(() => {
                using var store = new HistoryStore(profile);
                return (store.HistoryOf(id, troop, code), store.SettlementsAt(id));
            });
            if (version != request) return;
            Body.Children.Clear();
            scrollHome();
            var top = Grid("*,Auto");
            top.Place(Caps($"{Entry.Date(snapshot)}   ✦   {snapshot.CampaignTime}"));
            var back = Link(Text("‹ Directory", 19, Wine, true), "Back to directory", () => {
                selected = null;
                Draw();
            });
            top.Place(back, 1);
            Body.Children.Add(top);
            var row = register.Rows.Find(r => r.Noble.TroopId == troop && r.Noble.Id == code);
            string identity = $"Troop #{troop}    ·    {code}";
            if (row == null) {
                ToolTip.SetTip(top, identity);
                Body.Children.Add(Text("This noble is missing from the register for this save."));
                if (history.LastAppearance == null) return;
            } else {
                var n = row.Noble;
                var heading = Heading(n.Name, 36);
                heading.Margin = new Thickness(0, 4, 0, 2);
                ToolTip.SetTip(heading, identity);
                Body.Children.Add(heading);
                var roles = new List<string>();
                if (n.Ruler == true) roles.Add("Ruler");
                if (n.Origin == "claimant") roles.Add("Claimant");
                if (n.Origin == "companion") roles.Add("Companion lord");
                if (n.Origin == "lord" && n.Ruler != true) roles.Add("Lord");
                if (n.Faction != null) roles.Add(n.Faction);
                if (n.Active != null) roles.Add(n.Active.Value ? "Active" : "Inactive");
                if (n.Captive != null) roles.Add(n.Captive.Value ? "Captive" : "Free");
                Body.Children.Add(Text(string.Join("   ·   ", roles), 18, Blue, true));
                var facts = new List<string>();
                if (n.Renown != null) facts.Add($"Renown  {Digits(n.Renown.Value)}");
                if (n.Controversy != null) facts.Add($"Controversy  {Digits(n.Controversy.Value)}");
                if (n.BaseRelation != null) facts.Add($"Base relation  {Signed(n.BaseRelation)}");
                if (n.Relation - n.BaseRelation is long adjustment && adjustment != 0)
                    facts.Add($"Adjustment  {Signed(adjustment)}");
                if (facts.Count != 0) Body.Children.Add(Text(string.Join("    ·    ", facts), 18));
                if (n.Party is string party)
                    Body.Children.Add(Text(n.Captive == true ? $"Held by {party}" : $"Leads {party}", 17));
                if (n.Center is string town) Body.Children.Add(Text($"Recorded location   ·   {town}", 17));
            }
            if (Timeline.LastOrDefault()?.Save.Transfers != null) {
                var held = lands.Where(s => s.OwnerCode == code).Select(s => s.Name).Order().ToArray();
                string possessions = held.Length > 0 ? string.Join(", ", held) :
                    lands.Any(s => s.Ownership == "Unknown") ? "None confirmed" : "None";
                Body.Children.Add(Text("Fiefs   ·   " + possessions, 18, Blue, true));
            }
            RealmPage.FiefHistory(Body, Timeline, code);
            var band = Grid("*,*,*,*,*");
            band.Margin = new Thickness(0, 9, 0, 6);
            void Stat(int index, string label, long? value)
            {
                var pair = new StackPanel();
                pair.Children.Add(Caps(label, size: 16));
                pair.Children.Add(Text(Signed(value), 20, Tone(value), true));
                band.Place(pair, index);
            }
            Stat(0, "Relation", row?.Noble.Relation);
            Stat(1, "Previous", row?.Previous);
            Stat(2, "Change", row?.Change);
            Stat(3, "Highest", history.Highest);
            Stat(4, "Lowest", history.Lowest);
            Body.Children.Add(band);
            var first = history.Observations.First(x => x.Name != null);
            var last = history.Observations.Last(x => x.Name != null);
            static string Stamp(NobleObservation r) => $"{Date(r.Date)}  {r.Time}";
            Body.Children.Add(Text($"First listed   {Stamp(first)}     ·     Last listed   {Stamp(last)}", 17, Blue));
            var ledger = new StackPanel();
            Body.Children.Add(ledger);
            void HistoryPage(int p)
            {
                ledger.Children.Clear();
                const string widths = "37*,33*,15*,15*";
                string[] headers = ["Date & time", "Faction", "Relation", "Change"];
                var headings = Grid(widths);
                headings.Margin = new Thickness(0, 8, 0, 1);
                for (int i = 0; i < headers.Length; i++) {
                    var caption = Caps(headers[i], size: 16);
                    if (i > 1) caption.HorizontalAlignment = HorizontalAlignment.Right;
                    headings.Place(caption, i);
                }
                ledger.Children.Add(headings);
                ledger.Children.Add(DoubleRule());
                foreach (var item in history.Observations.Skip(p * PageSize).Take(PageSize)) {
                    var line = Grid(widths);
                    line.Margin = new Thickness(0, 2);
                    line.Place(Text(Stamp(item), 17));
                    string faction = item.Name == null ? item.Recorded ? "Absent" : "Not recorded" : item.Faction ?? "—";
                    line.Place(Text((item.FactionChanged == true ? "→ " : "") + faction, 17,
                        item.FactionChanged == true ? Wine : Brown), 1);
                    line.Place(Amount(Signed(item.Relation), Tone(item.Relation)), 2);
                    line.Place(Amount(Signed(item.Change), Tone(item.Change)), 3);
                    ledger.Children.Add(line);
                    ledger.Children.Add(Rule());
                }
                if (history.Observations.Count > PageSize)
                    ledger.Children.Add(Pager(p, history.Observations.Count, HistoryPage));
            }
            HistoryPage((history.Observations.Count - 1) / PageSize);
            if (row != null && Standing(row.Noble.Name, row.Change) is string sentence)
                Body.Children.Add(Text(sentence, 18, Tone(row.Change)));
        } catch (Exception e) { Error(version, e); }
    }
}
