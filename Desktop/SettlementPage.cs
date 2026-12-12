using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static WarbandChronicle.Ink;
using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

sealed partial class RealmPage
{
    Settlement[] places = [];
    SettlementFilter placeFilter = new();
    readonly StackPanel placeRows = new();
    int placeSize = 5, placePage, detailTab;
    string? placeCode;
    bool mine;

    static string PlaceCounts(Settlement[] lands) => string.Join("    ·    ",
        new[] { "town", "castle", "village" }.Select(k =>
            Count(lands.Count(s => s.Kind.Equals(k, StringComparison.OrdinalIgnoreCase)), k)));

    void SelectPlace(string? code)
    {
        placeCode = code;
        detailTab = 0;
        Open(3);
    }

    static TextBlock Short(string value, int size, IBrush ink, bool bold = false)
    {
        var t = Text(value, size, ink, bold, size + 4);
        t.TextWrapping = TextWrapping.NoWrap;
        t.TextTrimming = TextTrimming.CharacterEllipsis;
        t.Margin = new Thickness(0, 0, 5, 0);
        return t;
    }

    void PlaceDirectory()
    {
        Title("Settlements", Sections(["Directory", "My Fiefs"], mine ? 1 : 0, n => { mine = n == 1; Draw(); }));
        if (entries[index].Save.Transfers == null) {
            Body.Children.Add(Text("No settlement records for this save. Import the original save again to restore them."));
            return;
        }
        if (mine) { MyFiefs(); return; }
        var tools = Grid("29*,25*,27*,19*");
        tools.Margin = new Thickness(0, 0, 0, 6);
        var search = new TextBox { Classes = { "parchment" }, PlaceholderText = "Search by name",
            FontSize = 17, Padding = new Thickness(7, 3), MinHeight = 32, Text = placeFilter.Search };
        search.TextChanged += (_, _) => {
            if (placeRows.Parent != Body || search.Text == placeFilter.Search || tools.Parent != Body) return;
            placeFilter.Search = search.Text ?? "";
            placePage = 0;
            DrawPlaces();
        };
        tools.Place(search);

        void Picker(int column, string title, string label, Action action)
        {
            var pick = Link(Short(label + "  ▾", 17, Blue, true), title, action);
            pick.HorizontalAlignment = HorizontalAlignment.Right;
            ToolTip.SetTip(pick, title + "   ·   " + label);
            tools.Place(pick, column);
        }
        Picker(1, "Filter settlements", placeFilter.Group, async () => {
            var group = await Dialogs.Choose("Show settlements", SettlementFilter.Groups, s => s).ShowDialog<string?>(owner);
            if (group != null) { placeFilter.Group = group; placePage = 0; Draw(); }
        });
        Picker(2, "Filter by kingdom", realm?.Find(placeFilter.Faction)?.Name ?? "All kingdoms", async () => {
            var kingdoms = places.Where(s => s.FactionId != null).Select(s => new Choice(s.FactionId, s.Kingdom!))
                .Distinct().OrderBy(k => k.Name).Prepend(new(null, "All kingdoms"));
            var choice = await Dialogs.Choose("Choose a kingdom", kingdoms, k => k.Name).ShowDialog<Choice?>(owner);
            if (choice != null) { placeFilter.Faction = choice.Id; placePage = 0; Draw(); }
        });
        Picker(3, "Sort settlements", placeFilter.Order + (placeFilter.Descending ? " ↓" : " ↑"), async () => {
            var order = await Dialogs.Choose("Sort by", SettlementFilter.Orders, s => s == placeFilter.Order ?
                s + (placeFilter.Descending ? "   ↑" : "   ↓") : s).ShowDialog<string?>(owner);
            if (order == null) return;
            placeFilter.Descending = order == placeFilter.Order ? !placeFilter.Descending :
                order is "Prosperity" or "Relation" or "Garrison";
            placeFilter.Order = order;
            placePage = 0;
            Draw();
        });
        Body.Children.Add(tools);
        Body.Children.Add(placeRows);
        DrawPlaces();
    }

    void DrawPlaces()
    {
        placeRows.Children.Clear();
        var rows = placeFilter.Apply(places, entries[index].Save.Transfers ?? []);
        placePage = Math.Min(placePage, Math.Max(0, (rows.Count - 1) / placeSize));
        const string widths = "26*,30*,26*,18*";
        var labels = Grid(widths);
        string[] headers = ["Settlement", "Kingdom", "Owner", "Prosperity"];
        for (int i = 0; i < headers.Length; i++) {
            var label = Caps(headers[i], size: 16);
            if (i == 3) label.TextAlignment = TextAlignment.Right;
            labels.Place(label, i);
        }
        placeRows.Children.Add(labels);
        placeRows.Children.Add(DoubleRule());
        if (placeFilter.Group is "New owners" or "Changed hands") {
            string message = entries[index].Parent?.Transfers == null ? "No earlier register to compare." :
                placeFilter.Group == "Changed hands" ? "Changes in rule or ownership since the previous save." :
                "Changes in ownership since the previous save.";
            placeRows.Children.Add(Text(message, 17, Blue));
        }
        if (rows.Count == 0) {
            placeRows.Children.Add(Text("No matching settlements.", 19));
            placeRows.Children.Add(Link(Text("Clear filters", 18, Blue, true), "Clear filters", () => {
                placeFilter = new(); Draw();
            }));
            return;
        }
        foreach (var s in rows.Skip(placePage * placeSize).Take(placeSize)) {
            var cells = Grid(widths, "Auto,Auto");
            cells.Place(Short(s.Name, 18, Blue, true));
            cells.Place(Short(s.Kind, 16, Brown), row: 1);
            cells.Place(Short(s.Kingdom ?? "Unknown", 17, Brown), 1);
            bool quiet = s.Status is "Normal" or "No siege";
            cells.Place(Short(s.Status ?? "Status unknown", 16, quiet ? Brown : Wine, !quiet), 1, 1);
            cells.Place(Short(s.Lord == 0 ? "You" : s.Owner, 17, s.Lord == 0 ? Wine : Brown), 2);
            string note = placeFilter.Order == "Relation" ? $"Relation   {Signed(s.Relation)}"
                : $"{SettlementText.Troops(s)}   {Value(s.Garrison)}";
            cells.Place(Short(note, 16, Brown), 2, 1);
            var value = Short(Value(s.Prosperity), 18, Brown, true);
            var wealth = Short(s.Wealth ?? "Unknown", 16, Brown);
            value.TextAlignment = wealth.TextAlignment = TextAlignment.Right;
            cells.Place(value, 3);
            cells.Place(wealth, 3, 1);
            var open = Row(cells, s.Name, () => SelectPlace(s.Code), 3);
            ToolTip.SetTip(open, $"{s.Name}   ·   {s.Kingdom ?? "Unknown"}   ·   {s.Owner}");
            placeRows.Children.Add(open);
            placeRows.Children.Add(Rule());
        }
        placeRows.Children.Add(NobilityPage.Pager(placePage, rows.Count, n => { placePage = n; DrawPlaces(); }, placeSize));
    }

    static string Value(long? n) => n is long value ? Digits(value) : "—";

    void MyFiefs()
    {
        var held = places.Where(s => s.Lord == 0).OrderBy(s => s.Name).ToArray();
        bool uncertain = places.Any(s => s.Ownership == "Unknown");
        if (held.Length == 0)
            Body.Children.Add(Text(uncertain ? "No confirmed fiefs. Some owners are unknown." : "You hold no fiefs."));
        else {
            Body.Children.Add(Text($"{Count(held.Length, "fief")}    ·    {PlaceCounts(held)}", 20, Blue, true));
            if (uncertain) Body.Children.Add(Text("Some owners are unknown.", 17));
            foreach (var s in held) {
                Body.Children.Add(Rule());
                var line = Grid("*,Auto");
                line.Place(Text(s.Name + "  ›", 19, Blue, true));
                line.Place(Text($"Prosperity   {Value(s.Prosperity)}    ·    {SettlementText.Troops(s)}   {Value(s.Garrison)}", 17), 1);
                Body.Children.Add(Row(line, s.Name, () => SelectPlace(s.Code)));
                Accounts(s);
            }
        }
        FiefHistory(Body, entries.Take(index + 1), "trp_player");
    }

    void Accounts(Settlement s)
    {
        var sums = new List<string>();
        if (s.Rents != null) sums.Add("Rents   " + Coins(s.Rents.Value));
        if (s.Tariffs != null) sums.Add("Tariffs   " + Coins(s.Tariffs.Value));
        if (sums.Count > 0) Body.Children.Add(Text("Accumulated    ·    " + string.Join("    ·    ", sums), 17));
    }

    internal static void FiefHistory(StackPanel panel, IEnumerable<Entry> path, string ownerCode)
    {
        bool title = false, incomplete = false;
        foreach (var e in path) {
            if (e.Save.Transfers == null) incomplete = true;
            if (e.Parent == null || e.Save.Transfers == null) continue;
            var changes = e.Save.Transfers.Where(t => t.From == ownerCode || t.To == ownerCode).ToArray();
            if (changes.Length == 0) continue;
            if (!title) { panel.Children.Add(Caps("Changes in holdings")); title = true; }
            var a = e.Parent.Info;
            panel.Children.Add(Text(SettlementText.Span(a.CampaignDate, a.CampaignTime, e.Info.CampaignDate, e.Info.CampaignTime), 17, Wine, true));
            foreach (var c in changes)
                panel.Children.Add(Text((c.To == ownerCode ? "Gained   " : "Lost   ") + c.Name, 18));
        }
        if (incomplete) panel.Children.Add(Text("Some saves have no settlement records.", 17, Wine));
    }
}
