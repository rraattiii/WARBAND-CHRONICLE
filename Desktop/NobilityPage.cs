using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static WarbandChronicle.Ink;
using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

sealed partial class NobilityPage(Window owner, string? profile, Action scrollHome)
{
    const int PageSize = 7;
    int directorySize = PageSize;
    const string Widths = "29*,29*,14*,14*,14*";
    static readonly IBrush Green = Brush.Parse("#254E2C");
    static IBrush Tone(long? value) => value switch { < 0 => Wine, > 0 => Green, _ => Brown };
    static string Value(long? n) => n == null ? "—" : Digits(n.Value);
    readonly RegisterFilter filter = new();
    readonly StackPanel list = new();
    SnapshotInfo snapshot = null!;
    Register register = null!;
    int page, request;
    bool overview;
    (int Troop, string Code)? selected;
    public StackPanel Body { get; } = new();
    public Task Ready { get; private set; } = Task.CompletedTask;

    public void FitDirectory(double height)
    {
        // Allow for the title, filters, header and page turn controls.
        int capacity = Math.Clamp((int)((height - 200) / 36), 5, 30);
        if (capacity == directorySize) return;
        page = page * directorySize / capacity;
        directorySize = capacity;
        if (list.Parent != null) DrawRows();
    }

    public Entry[] Timeline { get; set; } = [];

    public void ShowOwner(SnapshotInfo info, int troop, string code)
    {
        selected = (troop, code);
        overview = false;
        snapshot = info;
        Ready = Load(info, ++request);
    }

    public void ShowFaction(SnapshotInfo info, int id)
    {
        filter.Search = "";
        filter.Group = RegisterFilter.Options[0];
        filter.Faction = id;
        page = 0;
        overview = false;
        selected = null;
        if (snapshot?.Id == info.Id && Ready.IsCompletedSuccessfully && register?.SnapshotId == info.Id)
            Draw();
        else {
            snapshot = info;
            Ready = Load(info, ++request);
        }
    }

    public void Show(SnapshotInfo info)
    {
        if (snapshot?.Id == info.Id) return;
        snapshot = info;
        Ready = Load(info, ++request);
    }

    async Task Load(SnapshotInfo info, int version)
    {
        Body.Children.Clear();
        Body.Children.Add(Text("Opening the register…"));
        try {
            var data = await Task.Run(() => {
                using var store = new HistoryStore(profile);
                return store.DirectoryAt(info.Id);
            });
            if (version != request) return;
            register = data;
            if (!data.Rows.Any(r => r.Noble.FactionId == filter.Faction)) filter.Faction = null;
            if (selected is { } key) await Detail(key.Troop, key.Code, version);
            else Draw();
        } catch (Exception e) { Error(version, e); }
    }

    void Error(int version, Exception error)
    {
        if (version != request) return;
        Body.Children.Clear();
        Body.Children.Add(Text(PlayerMessages.History(error), 19, Wine));
        Body.Children.Add(Link(Text("Try again", 19, Blue, true), "Try again", () => Ready = Load(snapshot, ++request)));
    }

    void Draw()
    {
        Body.Children.Clear();
        scrollHome();
        var dateline = Grid("*,Auto");
        dateline.Place(Caps($"{Entry.Date(snapshot)}   ✦   {snapshot.CampaignTime}"));
        dateline.Place(Sections(["Directory", "Overview"], overview ? 1 : 0, n => { overview = n == 1; Draw(); }), 1);
        Body.Children.Add(dateline);
        var heading = Grid("*,Auto");
        var title = Heading("Nobility", 41);
        title.Margin = new Thickness(0, 3, 0, 6);
        heading.Place(title);
        if (register.Recorded)
            heading.Place(Text($"{Count(register.Rows.Count, "noble")}    ·    {Count(register.Rows.Count(r => r.Noble.Ruler == true), "ruler")}", 19, Blue, true), 1);
        Body.Children.Add(heading);
        if (!register.Recorded) {
            Body.Children.Add(Text("No noble register for this entry. Import the same save again to restore it."));
            return;
        }
        if (overview) { Overview(); return; }

        var tools = Grid("36*,28*,36*");
        var search = new TextBox { Classes = { "parchment" }, PlaceholderText = "Search by name",
            FontSize = 17, Padding = new Thickness(7, 3), Text = filter.Search, MinHeight = 32 };
        ToolTip.SetTip(search, "Search by name or type a troop ID starting with trp_.");
        search.TextChanged += (_, _) => {
            if (filter.Search == search.Text) return;
            filter.Search = search.Text ?? "";
            page = 0;
            DrawRows();
        };
        tools.Place(search);
        Button Picker(string label, Action action)
        {
            var caption = OneLine(label + "  ▾", 17, Blue, true);
            var b = Link(caption, label, action);
            b.HorizontalAlignment = HorizontalAlignment.Right;
            ToolTip.SetTip(b, label);
            return b;
        }
        tools.Place(Picker(filter.Group, PickGroup), 1);
        string faction = filter.Faction == null ? "All factions" :
            register.Rows.First(r => r.Noble.FactionId == filter.Faction).Noble.Faction!;
        tools.Place(Picker(faction, PickFaction), 2);
        tools.Margin = new Thickness(0, 0, 0, 8);
        Body.Children.Add(tools);
        Body.Children.Add(list);
        DrawRows();
    }

    async void PickGroup()
    {
        string? choice = await Dialogs.Choose("Show nobles", RegisterFilter.Options, s => s)
            .ShowDialog<string?>(owner);
        if (choice == null) return;
        filter.Group = choice;
        page = 0;
        Draw();
    }

    sealed record Realm(int? Id, string Label);

    async void PickFaction()
    {
        var realms = register.Rows.Where(r => r.Noble.FactionId.HasValue)
            .Select(r => new Realm(r.Noble.FactionId, r.Noble.Faction!)).Distinct()
            .OrderBy(r => r.Label).Prepend(new(null, "All factions"));
        var choice = await Dialogs.Choose("Choose a faction", realms, r => r.Label).ShowDialog<Realm?>(owner);
        if (choice == null) return;
        filter.Faction = choice.Id;
        page = 0;
        Draw();
    }

    static TextBlock OneLine(string value, int size, IBrush brush, bool strong = false)
    {
        var t = Text(value, size, brush, strong, 24);
        t.TextWrapping = TextWrapping.NoWrap;
        t.TextTrimming = TextTrimming.CharacterEllipsis;
        return t;
    }

    static TextBlock Amount(string value, IBrush ink)
    {
        var t = Text(value, 18, ink, true, 24);
        t.FontFeatures = Figures;
        t.TextAlignment = TextAlignment.Right;
        return t;
    }

    void DrawRows()
    {
        list.Children.Clear();
        var results = filter.Apply(register.Rows);
        page = Math.Min(page, Math.Max(0, (results.Count - 1) / directorySize));
        var header = Grid(Widths);
        string[] headings = ["Name", "Faction", "Relation", "Change", "Renown"];
        for (int i = 0; i < headings.Length; i++) {
            int column = i;
            string mark = filter.Sort == i ? filter.Descending ? " ↓" : " ↑" : "";
            var title = Caps(headings[i] + mark, Wine, 16, 0);
            var sort = Link(title, "Sort by " + headings[i], () => {
                filter.Descending = filter.Sort == column ? !filter.Descending : column >= 2;
                filter.Sort = column;
                page = 0;
                DrawRows();
            });
            sort.HorizontalAlignment = i < 2 ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            ToolTip.SetTip(sort, i == 3 ? "Change since the last save" : "Sort by " + headings[i]);
            header.Place(sort, i);
        }
        list.Children.Add(header);
        list.Children.Add(DoubleRule());
        if (results.Count == 0) {
            list.Children.Add(Text(filter.Group == "Changed" ? "No matching changes in standing since the last save." :
                "No nobles match your search.", 19));
            list.Children.Add(Link(Text("Clear filters", 18, Blue, true), "Clear filters", () => {
                filter.Search = "";
                filter.Group = RegisterFilter.Options[0];
                filter.Faction = null;
                Draw();
            }));
            return;
        }
        foreach (var row in results.Skip(page * directorySize).Take(directorySize)) {
            var n = row.Noble;
            var cells = Grid(Widths);
            var name = OneLine(n.Name, 18, Blue, true);
            name.Margin = new Thickness(0, 0, 6, 0);
            cells.Place(name);
            cells.Place(OneLine(n.Faction ?? "—", 16, Brown), 1);
            cells.Place(Amount(Signed(n.Relation), Tone(n.Relation)), 2);
            cells.Place(Amount(Signed(row.Change), Tone(row.Change)), 3);
            cells.Place(Amount(Value(n.Renown), Brown), 4);
            var open = Link(cells, $"{n.Name} · {n.Id}", () => {
                selected = (n.TroopId, n.Id);
                Ready = Detail(n.TroopId, n.Id, ++request);
            });
            open.HorizontalAlignment = open.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            open.Padding = new Thickness(0, 4);
            open.Classes.Add("choice");
            ToolTip.SetTip(open, $"{n.Name}   ·   {n.Faction ?? "—"}   ·   #{n.TroopId}");
            list.Children.Add(open);
            list.Children.Add(Rule());
        }
        list.Children.Add(Pager(page, results.Count, p => { page = p; DrawRows(); }, directorySize));
    }

    internal static Grid Pager(int position, int count, Action<int> select, int size = PageSize)
    {
        var nav = Grid("*,Auto,*");
        nav.Margin = new Thickness(0, 7, 0, 0);
        int start = position * size;
        var previous = Link(Text("‹ Previous", 18, Wine, true), "Previous page", () => select(position - 1));
        var next = Link(Text("Next ›", 18, Wine, true), "Next page", () => select(position + 1));
        previous.IsEnabled = position > 0;
        next.IsEnabled = start + size < count;
        next.HorizontalAlignment = HorizontalAlignment.Right;
        nav.Place(previous);
        nav.Place(Text($"{Digits(start + 1)}–{Digits(Math.Min(count, start + size))} of {Digits(count)}", 17), 1);
        nav.Place(next, 2);
        return nav;
    }
}
