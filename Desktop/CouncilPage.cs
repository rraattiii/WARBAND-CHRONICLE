using Avalonia.Controls;
using static WarbandChronicle.Ink;
using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

sealed partial class RealmPage
{
    (Register Current, Register? Prior, Settlement[]? Old)? councilSource;
    int? councilId;
    int councilTab;
    Estate? firstLord, secondLord;
    string councilGroup = "All vassals", councilSort = "Name", query = "";
    static string Figure(long? n) => n is long value ? Digits(value) : "—";

    void RoyalCouncil()
    {
        Title("Royal Council", Sections(["Vassals", "Compare", "Changes"], councilTab, n => { councilTab = n; Draw(); }));
        if (realm == null || councilSource is not { Current.Recorded: true } source ||
            entries[index].Save.Transfers == null) {
            Body.Children.Add(Text("We need both the noble and settlement registers. Import this save again to restore them."));
            return;
        }
        var kingdoms = realm.Directory.Where(k => k.Active == true).ToArray();
        var kingdom = kingdoms.FirstOrDefault(k => k.Id == councilId) ??
            kingdoms.FirstOrDefault(k => k.Id == realm.PlayerFaction) ?? kingdoms.FirstOrDefault();
        if (kingdom == null) { Body.Children.Add(Text("No active kingdom recorded.")); return; }
        var book = Council.Build(kingdom, source.Current, places, source.Prior, source.Old);
        var line = Grid("*,Auto,Auto");
        line.Place(Link(Banner(kingdom, kingdom.Name + "  ▾"), "Council kingdom", async () => {
            var choice = await Dialogs.Choose("Kingdom", kingdoms, k => k.Name).ShowDialog<Kingdom?>(owner);
            if (choice == null) return;
            councilId = choice.Id;
            firstLord = secondLord = null;
            Draw();
        }));
        line.Place(Link(Text("Kingdom details    ", 18, Blue, true), "Kingdom details", () => { selected = kingdom.Id; Open(0); }), 1);
        line.Place(Link(Text("Atlas ›", 18, Blue, true), "Council Atlas", () => Ready = showAtlas(null)), 2);
        Body.Children.Add(line);
        string role = realm.PlayerRules(kingdom) ? "Your kingdom" : "Kingdom register";
        Body.Children.Add(Text($"{role} · {Count(book.Territory.Length, "settlement")} under its rule. You personally hold {book.Personal.Length} across the map.", 18));
        Body.Children.Add(Guide.LinkTo(owner,Topic.Council,"About relations and holdings  ›"));
        var lords = book.Vassals;
        if (councilTab == 2) {
            if (source.Prior?.Recorded != true || source.Old == null)
                Body.Children.Add(Text("No complete earlier register for comparison."));
            else if (book.Changes.Length == 0) Body.Children.Add(Text("No recorded changes among these vassals."));
            else foreach (string change in book.Changes) {
                Body.Children.Add(Rule());
                Body.Children.Add(Text(change, 19));
            }
            return;
        }
        if (councilTab == 1) { CompareLords(lords); return; }
        int empty = lords.Count(e => e.Lands.Length == 0), one = lords.Count(e => e.Lands.Length == 1);
        Body.Children.Add(Text($"{lords.Length} vassals    ·    {empty} without recorded land    ·    {one} with one fief    ·    {lords.Length - empty - one} with several", 18, Wine, true));
        Body.Children.Add(Text($"Unassigned · {PlaceCounts(book.Unassigned)}", 17));
        if (book.Uncertain) Body.Children.Add(Text("Some holders are unknown. Estate counts are minimums.", 17, Wine));
        var tools = Grid("*,Auto,Auto");
        var field = new TextBox { Classes = { "parchment" }, Text = query, PlaceholderText = "Find a vassal", FontSize = 17 };
        tools.Place(field);
        var list = new StackPanel();
        Body.Children.Add(tools);
        Body.Children.Add(list);
        field.TextChanged += (_, _) => {
            if (tools.Parent != Body || field.Text == query) return;
            query = field.Text ?? ""; Rows();
        };
        void Picker(bool sort, string[] options) {
            string label = sort ? "Sort vassals" : "Filter vassals";
            tools.Place(Link(Text("    " + (sort ? councilSort : councilGroup) + " ▾", 18, Blue, true), label, async () => {
                var choice = await Dialogs.Choose(label, options, s => s).ShowDialog<string?>(owner);
                if (choice == null) return;
                if (sort) councilSort = choice; else councilGroup = choice;
                Refresh(); Rows();
            }), sort ? 2 : 1);
        }
        void Rows() {
            list.Children.Clear();
            var results = lords.Where(e => e.Lord.Name.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase))
                .Where(e => councilGroup switch {
                    "No recorded land" => e.Lands.Length == 0, "With land" => e.Lands.Length > 0,
                    "Negative" => e.Lord.Relation < 0, "Positive" => e.Lord.Relation > 0,
                    "Changed allegiance" => e.Changed, "Captive" => e.Lord.Captive == true, _ => true
                }).OrderByDescending(e => councilSort switch {
                    "Relation" => e.Lord.Relation, "Renown" => e.Lord.Renown,
                    "Holdings" => e.Lands.Length, "Towns" => e.Of("Town"), "Castles" => e.Of("Castle"),
                    "Villages" => e.Of("Village"), _ => 0
                }).ThenBy(e => e.Lord.Name).ThenBy(e => e.Lord.TroopId).ToArray();
            string[] heads = ["Vassal", "Relation", "Renown", "Fiefs", "Review"];
            Grid Line(string[] values) {
                var row = Grid("38*,16*,16*,11*,19*");
                for (int i = 0; i < values.Length; i++)
                    row.Place(Cell(values[i], i == 0 ? Blue : Brown, i == 0, i > 0), i);
                return row;
            }
            list.Children.Add(Line(heads));
            list.Children.Add(DoubleRule());
            if (results.Length == 0) list.Children.Add(Text("No matching vassals."));
            foreach (var e in results) {
                var cells = Line([e.Lord.Name, Figure(e.Lord.Relation), Figure(e.Lord.Renown), Digits(e.Lands.Length)]);
                cells.Place(Link(Text("Compare", 17, Blue, true), "Compare " + e.Lord.Name, () => {
                    firstLord = e; secondLord = null; councilTab = 1; Draw();
                }), 4);
                var name = (Control)cells.Children[0];
                cells.Children.Remove(name);
                cells.Place(Link(name, e.Lord.Name, () => Profile(e)), 0);
                list.Children.Add(cells);
                list.Children.Add(Rule());
            }
        }
        void Refresh() {
            tools.Children.RemoveRange(1, tools.Children.Count - 1);
            Picker(false, ["All vassals", "No recorded land", "With land", "Negative", "Positive", "Changed allegiance", "Captive"]);
            Picker(true, ["Name", "Relation", "Renown", "Holdings", "Towns", "Castles", "Villages"]);
        }
        Refresh();
        Rows();
    }

    void Profile(Estate e)
    {
        section = 2;
        ++request;
        Header();
        Body.Children.Add(nobles.Body);
        nobles.Timeline = entries.Take(index + 1).ToArray();
        nobles.ShowOwner(Current, e.Lord.TroopId, e.Lord.Id);
        Ready = nobles.Ready;
    }

    void CompareLords(Estate[] lords)
    {
        firstLord ??= lords.FirstOrDefault();
        secondLord ??= lords.FirstOrDefault(e => e != firstLord);
        if (firstLord == null || secondLord == null) {
            Body.Children.Add(Text("Two recorded vassals are needed to compare estates."));
            return;
        }
        var columns = Grid("*,*");
        Body.Children.Add(columns);
        void Column(int at, Estate e) {
            var n = e.Lord;
            var panel = new StackPanel { Margin = new(5) };
            columns.Place(panel, at);
            panel.Children.Add(Link(Text(n.Name + "  ▾", 21, Blue, true), "Choose vassal " + (at + 1), async () => {
                var next = await Dialogs.Choose("Choose a vassal", lords.Where(x => x != (at == 0 ? secondLord : firstLord)),
                    x => $"{x.Lord.Name} · {x.Lands.Length} fiefs · #{x.Lord.TroopId}").ShowDialog<Estate?>(owner);
                if (next == null) return;
                if (at == 0) firstLord = next; else secondLord = next;
                Draw();
            }));
            panel.Children.Add(Table(["Standing", "Value"], [
                ["Relation", Figure(n.Relation)], ["Base relation", Figure(n.BaseRelation)], ["Change", Figure(e.Change)],
                ["Renown", Figure(n.Renown)], ["Captive", n.Captive switch { true => "Yes", false => "No", _ => "—" }],
                ["Earlier fiefs", Figure(e.Earlier?.Length)], ["Fiefs", Figure(e.Lands.Length)]
            ], "65*,35*", 3));
            panel.Children.Add(Link(Text("Noble history ›", 18, Blue, true), "View " + n.Name, () => Profile(e)));
            panel.Children.Add(Text(PlaceCounts(e.Lands), 17));
            foreach (var land in e.Lands)
                panel.Children.Add(Link(Text(land.Name, 18, Blue), land.Name, () => SelectPlace(land.Code)));
        }
        Column(0, firstLord);
        Column(1, secondLord);
    }
}
