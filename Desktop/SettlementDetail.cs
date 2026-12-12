using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using static WarbandChronicle.Ink;
using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

sealed partial class RealmPage
{
    void PlaceDetail(List<SettlementVisit> visits)
    {
        Header();
        var s = visits.LastOrDefault()?.Place;
        var old = visits.Count > 1 ? visits[^2].Place : null;
        Title(s?.Name ?? "Settlement", Link(Text(mine ? "‹ My Fiefs" : "‹ Directory", 19, Blue, true),
            "Back to settlements", () => SelectPlace(null)));
        if (s == null) {
            Body.Children.Add(Text("This settlement is missing from the selected save."));
            return;
        }
        var line = Grid("*,Auto,Auto");
        line.Place(Text($"{s.Kind}   ·   {s.Status ?? "Status unknown"}", 19, Wine, true));
        line.Place(Link(Text("View on Atlas  ›     ", 18, Blue, true), "View on Atlas",
            () => Ready = showAtlas(s.Code)), 1);
        line.Place(Sections(["Overview", "Garrison", "History"], detailTab, n => {
            detailTab = n; PlaceDetail(visits);
        }), 2);
        Body.Children.Add(line);
        Body.Children.Add(DoubleRule());
        if (detailTab == 1) { Garrison(s); return; }
        if (detailTab == 2) { LandHistory(visits); return; }

        void Fact(string title, string value, Action? open = null)
        {
            var row = Grid("30*,70*");
            row.Margin = new Thickness(0, 3);
            row.Place(Caps(title, size: 17));
            row.Place(open == null ? Text(value, 18) : Link(Text(value + "  ›", 18, Blue, true), value, open), 1);
            Body.Children.Add(row);
            Body.Children.Add(Rule());
        }
        Fact("Kingdom", s.Kingdom ?? "Unknown", realm?.Find(s.FactionId)?.Listed == true ?
            () => { selected = s.FactionId; Open(0); } : null);
        Fact("Owner", s.Lord == 0 ? "You" : s.Owner, s.Ownership == "Noble" ?
            () => Open(2, holder: s) : null);
        if (old != null)
            Fact("Previous save", $"{old.Kingdom ?? "Unknown"}    ·    {old.Owner}");
        else if (visits.Count > 1) Body.Children.Add(Text("No record in the previous save.", 17, Wine));
        if (s.Kind == "Village")
            Fact("Bound to", s.BoundName ?? "Unknown", s.BoundCode == null ? null : () => SelectPlace(s.BoundCode));
        string delta = s.Prosperity - old?.Prosperity is long change && change != 0 ? $"    ({Signed(change)})" : "";
        Fact("Prosperity", s.Prosperity == null ? "Unknown" : $"{s.Wealth}    ·    {Value(s.Prosperity)}{delta}");
        Fact("Your relation", s.Relation == null ? "Unknown" : Signed(s.Relation));
        if (s.Improvements is { } list) Fact("Improvements", list.Length == 0 ? "None" : string.Join(", ", list));
        if (s.EnterpriseProduct != null) Fact("Your enterprise", s.EnterpriseProduct);
        Fact(SettlementText.Troops(s), $"{Value(s.Garrison)} in the ranks    ·    Prisoners   {Value(s.Prisoners)}",
            () => { detailTab = 1; PlaceDetail(visits); });
        Accounts(s);
    }

    void Garrison(Settlement s)
    {
        if (s.Roster == null) {
            Body.Children.Add(Text("No reliable troop roll for this save."));
            return;
        }
        long wounded = s.Roster.Where(t => !t.Prisoner).Sum(t => (long)t.Wounded);
        Body.Children.Add(Text($"{Value(s.Garrison)} in the ranks    ·    {Digits(wounded)} wounded    ·    Prisoners   {Value(s.Prisoners)}", 19, Blue, true));
        foreach (bool captive in new[] { false, true }) {
            var stacks = s.Roster.Where(t => t.Prisoner == captive).ToList();
            if (stacks.Count == 0) continue;
            Body.Children.Add(Table([captive ? "Prisoners" : "Troops", "Count", "Wounded"],
                stacks.Select(t => new[] { t.Name, Digits(t.Count), Digits(t.Wounded) }), "60*,18*,22*", 4));
        }
    }

    void LandHistory(List<SettlementVisit> visits)
    {
        // Keep the first observation after each gap, and page by interval.
        var records = new List<(string Stamp, List<string> Lines)>();
        SettlementVisit? previous = null;
        foreach (var v in visits) {
            if (v.Place == null) {
                if (previous != null || v == visits[0]) records.Add(("A gap in the settlement records.", []));
                previous = null;
                continue;
            }
            if (previous?.Place == null) {
                records.Add(($"{Date(v.Date)}   {v.Time}", [$"{v.Place.Owner}    ·    {v.Place.Kingdom ?? "Unknown"}"]));
            } else {
                var lines = SettlementText.Changes(previous.Place, v.Place);
                if (lines.Count > 0)
                    records.Add((SettlementText.Span(previous.Date, previous.Time, v.Date, v.Time), lines));
            }
            previous = v;
        }
        const int size = 6;
        var ledger = new StackPanel();
        Body.Children.Add(ledger);
        void Turn(int page)
        {
            scrollHome();
            ledger.Children.Clear();
            foreach (var (stamp, lines) in records.Skip(page * size).Take(size)) {
                ledger.Children.Add(Text(stamp, 17, Wine, true));
                foreach (string line in lines) ledger.Children.Add(Text(line, 18));
                ledger.Children.Add(Rule());
            }
            if (records.Count == 1) ledger.Children.Add(Text("No changes recorded so far.", 18));
            if (records.Count > size) ledger.Children.Add(NobilityPage.Pager(page, records.Count, Turn, size));
        }
        Turn((records.Count - 1) / size);
    }
}
