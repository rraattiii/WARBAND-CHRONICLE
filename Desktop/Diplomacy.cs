using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static WarbandChronicle.Ink;

namespace WarbandChronicle;

sealed partial class RealmPage
{
    static readonly IBrush Green = Brush.Parse("#30512C"), Ochre = Brush.Parse("#84550B");
    static IBrush Tone(string status) => status switch { "War" => Wine, "Peace" => Green, "Truce" => Ochre, _ => Brown };
    static string Raw(DiplomaticSide side) => side.Relation?.ToString("R", CultureInfo.InvariantCulture) ?? "—";
    static string Days(long? days) => days is >= 0 ? days.Value.ToString() : "—";
    int ledgerPage;

    void View(int choice)
    {
        view = choice;
        inspected = null;
        Draw();
    }

    void Diplomacy()
    {
        Title("Diplomacy", Sections(["Conflicts", "Matrix", "History"], view, View));
        if (view == 2) {
            var line = Grid("Auto,*");
            line.Place(Caps("Political history", size: 18));
            string name = realm?.Find(filter)?.Name ?? (filter == null ? "All kingdoms" : $"Faction #{filter}");
            var picker = Link(Text(name + "  ▾", 19, Blue, true), "Filter history", PickKingdom);
            picker.HorizontalAlignment = HorizontalAlignment.Right;
            line.Place(picker, 1);
            Body.Children.Add(line);
            Body.Children.Add(DoubleRule());
            Ledger(filter, compact: false);
        } else if (inspected is { } ids && realm!.Pair(ids.A, ids.B) is { Active: true } pair)
            Inspect(pair);
        else if (view == 1) Matrix();
        else Conflicts();
    }

    sealed record Choice(int? Id, string Name);
    async void PickKingdom()
    {
        var choices = (realm?.Directory ?? []).Select(k => new Choice(k.Id, k.Name))
            .Prepend(new(null, "All kingdoms"));
        var selected = await Dialogs.Choose("Filter political history", choices, k => k.Name)
            .ShowDialog<Choice?>(owner);
        if (selected == null) return;
        filter = selected.Id;
        ledgerPage = 0;
        Draw();
    }

    void Ledger(int? id, bool compact)
    {
        var groups = entries.Take(index + 1).Where(e => e.Parent != null)
            .Select(e => (Entry: e, Changes: (e.Save.Politics ?? []).Where(c =>
                id == null || c.Faction == id || c.Other == id).ToArray()))
            .Where(row => row.Changes.Length != 0).ToList();
        if (groups.Count == 0)
            Body.Children.Add(Text(index == 0 ? "First entry on this timeline." : "No changes observed on this timeline.", 18));
        const int size = 5;
        ledgerPage = Math.Clamp(ledgerPage, 0, Math.Max(0, (groups.Count - 1) / size));
        var visible = compact ? groups.TakeLast(1) : groups.Skip(size * ledgerPage).Take(size);
        foreach (var (e, changes) in visible) {
            var a = e.Parent!.Info;
            var b = e.Info;
            string start = a.CampaignDate == b.CampaignDate ? a.CampaignTime : $"{Entry.Date(a)}  {a.CampaignTime}";
            string span = a.CampaignDate == b.CampaignDate
                ? $"{Entry.Date(b)}    ·    {start} – {b.CampaignTime}"
                : $"{start} – {Entry.Date(b)}  {b.CampaignTime}";
            var stamp = Text(span + $"    ·    #{a.Id} – #{b.Id}", 17, Wine, true);
            stamp.Margin = new Thickness(0, 5, 0, 1);
            Body.Children.Add(stamp);
            foreach (var change in changes.Take(compact ? 1 : changes.Length))
                Body.Children.Add(Text(change.Text, 19));
            Body.Children.Add(Rule());
        }
        if (entries.Take(index + 1).Any(e => e.Save.Politics == null))
            Body.Children.Add(Text("Some saves lack political records. Gaps are excluded.", 17, Wine));
        if (compact && groups.Sum(g => g.Changes.Length) > 1)
            Body.Children.Add(Link(Text("Full kingdom history ›", 18, Blue, true), "Full kingdom history", () => {
                filter = id; ledgerPage = 0; view = 2; Open(1);
            }));
        if (!compact && groups.Count > size) {
            var nav = Grid("*,Auto,*");
            var previous = Link(Text("‹ Previous", 18, Wine, true), "Previous intervals", () => { ledgerPage--; Draw(); });
            previous.IsEnabled = ledgerPage > 0;
            var next = Link(Text("Next ›", 18, Wine, true), "Next intervals", () => { ledgerPage++; Draw(); });
            next.IsEnabled = (ledgerPage + 1) * size < groups.Count;
            next.HorizontalAlignment = HorizontalAlignment.Right;
            nav.Place(previous);
            nav.Place(Text($"{ledgerPage + 1} of {(groups.Count + size - 1) / size}", 17), 1);
            nav.Place(next, 2);
            Body.Children.Add(nav);
        }
    }

    void OpenPair(DiplomaticPair pair)
    {
        inspected = (pair.A, pair.B);
        Draw();
    }

    void Conflicts()
    {
        var pairs = realm!.ActivePairs.ToArray();
        void List(string state, string title, string empty)
        {
            var items = pairs.Where(p => p.Status == state).ToArray();
            Body.Children.Add(Caps($"{title}    ·    {items.Length}", Tone(state)));
            Body.Children.Add(DoubleRule());
            if (items.Length == 0) Body.Children.Add(Text(empty, 19));
            foreach (var pair in items) {
                var sides = Grid("*,70,*");
                var a = realm.Find(pair.A)!;
                var b = realm.Find(pair.B)!;
                sides.Place(Banner(a, a.Name));
                sides.Place(Cell(state == "War" ? "versus" : "with", Tone(state), true, true, 17), 1);
                sides.Place(Banner(b, b.Name), 2);
                Body.Children.Add(Row(sides, $"{a.Name} and {b.Name}", () => OpenPair(pair), 8));
                if (state == "Truce")
                    Body.Children.Add(Text($"Truce days, left to right   {Days(pair.Forward.TruceDays)}     ·     Right to left   {Days(pair.Reverse.TruceDays)}", 17));
                Body.Children.Add(Rule());
            }
        }
        List("War", "Current wars", "No wars recorded between active kingdoms.");
        Body.Children.Add(Flourish());
        List("Truce", "Truces", "No truces recorded between active kingdoms.");
        int unknown = pairs.Count(p => p.Status == "Unknown");
        Body.Children.Add(Text($"{pairs.Count(p => p.Status == "Peace")} pairs at peace    ·    {unknown} unknown", 18, Blue));
    }

    void Matrix()
    {
        var active = realm!.Directory.Where(k => k.Active == true).ToArray();
        if (active.Length < 2) {
            Body.Children.Add(Text("At least two recorded active kingdoms are needed for comparison."));
            return;
        }
        string widths = "42*," + string.Join(",", active.Select(_ => (58.0 / active.Length).ToString(CultureInfo.InvariantCulture) + "*"));
        var head = Grid(widths);
        head.Place(Caps("Active kingdoms", size: 18));
        for (int j = 0; j < active.Length; j++) {
            var label = Cell((j+1).ToString(), Wine, true, true);
            ToolTip.SetTip(label, active[j].Name);
            head.Place(label, j+1);
        }
        Body.Children.Add(head);
        Body.Children.Add(DoubleRule());
        for (int i = 0; i < active.Length; i++) {
            var a = active[i];
            var row = Grid(widths);
            row.Place(Banner(a, $"{i+1}   {a.Name}"));
            for (int j = 0; j < active.Length; j++) {
                var b = active[j];
                if (i == j) {
                    row.Place(new Border { Background = Brush.Parse("#1E613710"), Child = Cell("—", Brown, center: true) }, j+1);
                    continue;
                }
                var p = realm.Pair(a.Id, b.Id);
                string state = p?.Status ?? "Unknown";
                var mark = Cell(state == "Unknown" ? "?" : state[..1], Tone(state), true, true, 19);
                if (p == null) { row.Place(mark, j+1); continue; }
                string help = $"{a.Name} · {b.Name} · {state}";
                var button = Row(mark, help, () => OpenPair(p), 5);
                ToolTip.SetTip(button, help);
                row.Place(button, j+1);
            }
            Body.Children.Add(row);
            Body.Children.Add(Rule());
        }
        var key = new WrapPanel { Margin = new Thickness(0, 7, 0, 0) };
        foreach (string s in new[] { "War", "Peace", "Truce", "Unknown" })
            key.Children.Add(Cell((s == "Unknown" ? "?" : s[..1]) + "  " + s + "      ", Tone(s), true));
        key.Children.Add(Cell("—  Same kingdom", Brown));
        Body.Children.Add(key);
        Body.Children.Add(Text("Select a letter to inspect both directions.", 17));
    }

    void Inspect(DiplomaticPair pair)
    {
        var header = Grid("*,Auto");
        header.Place(Caps(pair.Status, Tone(pair.Status), 21));
        header.Place(Link(Text(view == 1 ? "‹ Matrix" : "‹ Conflicts", 19, Blue, true),
            "Back to diplomacy", () => View(view)), 1);
        Body.Children.Add(header);
        Body.Children.Add(DoubleRule());
        var a = realm!.Find(pair.A)!;
        var b = realm.Find(pair.B)!;
        Body.Children.Add(Banner(a, $"A    {a.Name}"));
        Body.Children.Add(Banner(b, $"B    {b.Name}"));
        var f = pair.Forward;
        var r = pair.Reverse;
        Body.Children.Add(Table(["Observation", "A to B", "B to A"], [
            ["Diplomatic state", f.Status, r.Status],
            ["Raw relation", Raw(f), Raw(r)],
            ["Truce days", Days(f.TruceDays), Days(r.TruceDays)],
            ["Provocation days", Days(f.ProvocationDays), Days(r.ProvocationDays)]
        ], "46*,27*,27*", 3));
        Body.Children.Add(Text("A dash means unavailable. A provocation alone does not establish war.", 17));
    }
}
