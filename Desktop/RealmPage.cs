using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static WarbandChronicle.Ink;
using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

sealed partial class RealmPage(Window owner, string? profile, Action scrollHome, Func<string?, Task> showAtlas)
{
    readonly NobilityPage nobles = new(owner, profile, scrollHome);
    Entry[] entries = [];
    int index, section, view, request;
    int? selected, filter;
    (int A, int B)? inspected;
    RealmState? realm;
    SnapshotInfo Current => entries[index].Info;
    public StackPanel Body { get; } = new() { Margin = new Thickness(0, 0, 8, 0) };
    public Task Ready { get; private set; } = Task.CompletedTask;
    public void FitDirectory(double height)
    {
        nobles.FitDirectory(height - 38);
        int next = Math.Clamp((int)((height - 214) / 51), 4, 24);
        if (next == placeSize) return;
        placePage = placePage * placeSize / next;
        placeSize = next;
        if (section == 3 && placeRows.Parent == Body) DrawPlaces();
    }

    public void FromAtlas(Settlement place, bool holder)
    {
        if (holder) Open(2, holder: place);
        else SelectPlace(place.Code);
    }

    public void OpenSettlements() => section = 3;

    public void Show(Entry[] path, int position)
    {
        if (entries == path && index == position) return;
        entries = path;
        index = position;
        councilSource = null;
        firstLord = secondLord = null;
        realm = null;
        places = [];
        Open(section);
    }

    void Open(int tab, int? faction = null, Settlement? holder = null)
    {
        section = tab;
        int version = ++request;
        Header();
        if (section == 2) {
            Body.Children.Add(nobles.Body);
            nobles.Timeline = entries.Take(index + 1).ToArray();
            if (holder?.Lord is > 0 && holder.OwnerCode != null)
                nobles.ShowOwner(Current, (int)holder.Lord, holder.OwnerCode);
            else if (faction.HasValue) nobles.ShowFaction(Current, faction.Value);
            else nobles.Show(Current);
            Ready = nobles.Ready;
        } else Ready = Load(Current.Id, version);
    }

    async Task Load(long id, int version)
    {
        try {
            if (realm == null) {
                Body.Children.Add(Text("Opening the register…"));
                var result = await Task.Run(() => {
                    using var store = new HistoryStore(profile);
                    return (State: store.GetRealm(id), Places: store.SettlementsAt(id));
                });
                if (version != request) return;
                realm = result.State;
                places = result.Places;
                if (!places.Any(s => s.FactionId == placeFilter.Faction)) placeFilter.Faction = null;
            }
            if (section == 5 && realm != null && councilSource == null) {
                var prior = entries[index].Parent;
                var source = await Task.Run(() => {
                    using var store = new HistoryStore(profile);
                    return (store.DirectoryAt(id), prior == null ? null : store.DirectoryAt(prior.Info.Id),
                        prior?.Transfers == null ? null : store.SettlementsAt(prior.Info.Id));
                });
                if (version != request) return;
                councilSource = source;
            }
            if (section == 3 && placeCode is string code) {
                Header();
                Body.Children.Add(Text("Opening the record…"));
                var history = await Task.Run(() => {
                    using var store = new HistoryStore(profile);
                    return store.SettlementHistory(id, code);
                });
                if (version != request) return;
                PlaceDetail(history);
            } else Draw();
        } catch (Exception e) {
            if (version != request) return;
            Header();
            Body.Children.Add(Text(PlayerMessages.History(e), 18, Wine));
            Body.Children.Add(Link(Text("Try again", 19, Blue, true), "Try again", () => Open(section)));
        }
    }

    void Header()
    {
        Body.Children.Clear();
        scrollHome();
        var header = Grid("*");
        header.Margin = new Thickness(0, 0, 0, 6);
        var tabs = Sections(["Kingdoms", "Diplomacy", "Nobility", "Settlements", "Atlas", "Council"], section, n => {
            if (n == 4) { Ready = showAtlas(null); return; }
            if (n == 3) placeCode = null;
            Open(n);
        });
        // Keep all six destinations inside the usable width, even beside a scrollbar.
        tabs.Spacing = 4;
        var strip = new Viewbox { Child = tabs, Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left };
        ToolTip.SetTip(strip, $"{Entry.Date(Current)}   ✦   {Current.CampaignTime}");
        header.Place(strip);
        Body.Children.Add(header);
        Body.Children.Add(DoubleRule());
    }

    void Title(string text, Control? action = null)
    {
        var line = Grid("*,Auto");
        var title = Heading(text, 39);
        title.Margin = new Thickness(0, 6, 0, 8);
        line.Place(title);
        if (action != null) line.Place(action, 1);
        Body.Children.Add(line);
    }

    void Draw()
    {
        Header();
        if (section == 3) { PlaceDirectory(); return; }
        if (section == 5) { RoyalCouncil(); return; }
        if (realm == null) {
            if (section == 1 && view == 2) Diplomacy();
            else {
                Title(section == 0 ? "Kingdoms" : "Diplomacy");
                Body.Children.Add(Text("No kingdom records for this entry. Import the same save again to restore them."));
                if (section == 1)
                    Body.Children.Add(Link(Text("Read earlier history ›", 19, Blue, true), "History", () => View(2)));
            }
            return;
        }
        if (section == 1) Diplomacy();
        else if (realm.Directory.FirstOrDefault(k => k.Id == selected) is { } k) Details(k);
        else Directory();
    }

    static TextBlock Cell(string label, IBrush ink, bool bold = false, bool center = false, int size = 18)
    {
        var t = Text(label, size, ink, bold, 24);
        if (center) t.TextAlignment = TextAlignment.Center;
        t.FontFeatures = Figures;
        return t;
    }

    static Button Row(Control cells, string label, Action click, int padding = 6)
    {
        var row = Link(cells, label, click);
        row.HorizontalAlignment = row.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        row.Padding = new Thickness(0, padding);
        row.Classes.Add("choice");
        return row;
    }

    static Grid Banner(Kingdom k, string label)
    {
        var banner = Grid("25,*");
        // A plain shield-shaped colour swatch drawn entirely from the saved tint.
        banner.Place(new Avalonia.Controls.Shapes.Polygon {
            Points = [new(1,1), new(17,1), new(16,13), new(13,17), new(9,20), new(5,17), new(2,13)],
            Stroke = Brown, StrokeThickness = 1.2, Fill = new SolidColorBrush(Color.FromUInt32(k.Colour)),
            Width = 19, Height = 22, VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left, Opacity = .84
        });
        banner.Place(Cell(label, Blue, true), 1);
        return banner;
    }

    void Directory()
    {
        var state = realm!;
        var kingdoms = state.Directory.ToArray();
        bool uncertain = state.ActivePairs.Any(p => p.Status == "Unknown");
        string warsRecorded = Count(state.ActivePairs.Count(p => p.Status == "War"), uncertain ? "recorded war" : "war");
        Title("Kingdoms", Text($"{Digits(kingdoms.Count(k => k.Active == true))} active    ·    {warsRecorded}", 19, Blue, true));
        if (kingdoms.Length == 0) {
            Body.Children.Add(Text("No kingdoms listed in this save."));
            return;
        }
        const string widths = "39*,27*,11*,9*,14*";
        var headings = Grid(widths);
        string[] names = ["Kingdom", "Ruler", "Nobles", "Wars", "Status"];
        for (int i = 0; i < names.Length; i++) {
            var t = Caps(names[i], size: 17);
            if (i > 1) t.TextAlignment = TextAlignment.Center;
            headings.Place(t, i);
        }
        Body.Children.Add(headings);
        Body.Children.Add(DoubleRule());
        foreach (var k in kingdoms) {
            var cells = Grid(widths);
            cells.Place(Banner(k, k.Name));
            cells.Place(Cell(state.Office(k, k.Leader) ?? "—", Brown), 1);
            cells.Place(Cell(state.ActiveCount(k.Id).ToString(), Brown, center: true), 2);
            var pairs = state.ActivePairs.Where(p => p.Includes(k.Id)).ToArray();
            int wars = pairs.Count(p => p.Status == "War");
            string count = k.Active != true ? "—" : wars + (pairs.Any(p => p.Status == "Unknown") ? "?" : "");
            cells.Place(Cell(count, wars > 0 ? Wine : Brown, wars > 0, true), 3);
            cells.Place(Cell(k.Status, Brown, center: true, size: 17), 4);
            var row = Row(cells, k.Name, () => { selected = k.Id; Draw(); }, 7);
            ToolTip.SetTip(row, $"{k.Name}   ·   {k.Code}   ·   #{k.Id}");
            Body.Children.Add(row);
            Body.Children.Add(Rule());
        }
        var note = Text($"Your allegiance   ·   {state.Affiliation ?? "Unknown"}", 18, Blue, true);
        note.Margin = new Thickness(0, 9, 0, 0);
        Body.Children.Add(note);
        Body.Children.Add(Text("The noble count includes active rulers and lords.", 17));
        if (uncertain) Body.Children.Add(Text("A question mark means some relations are unknown.", 17));
    }

    void Details(Kingdom k)
    {
        var state = realm!;
        Title(string.IsNullOrWhiteSpace(k.Name) ? "Unknown kingdom" : k.Name, Link(Text("‹ Kingdoms", 19, Blue, true), "Back to kingdoms", () => { selected = null; Draw(); }));
        Body.Children.Add(Link(Text("Royal Council  ›", 19, Blue, true), "Royal Council", () => {
            councilId = k.Id; firstLord = secondLord = null; Open(5);
        }));
        var intro = Grid("*,Auto");
        intro.Place(Banner(k, state.PlayerRules(k) ? "Your kingdom" : k.Status));
        int count = state.ActiveCount(k.Id);
        string roll = Count(count, "active noble");
        int total = state.Members.Count(m => m.FactionId == k.Id);
        intro.Place(total > 0
            ? Link(Text(roll + (total == 1 ? "    ·    View noble ›" : $"    ·    View all {Digits(total)} nobles ›"), 19, Blue, true), "View register", () => Open(2, k.Id))
            : Text(roll, 19), 1);
        Body.Children.Add(intro);
        Body.Children.Add(DoubleRule());

        void Line(string label, string value, IBrush? color = null)
        {
            var line = Grid("30*,70*");
            line.Margin = new Thickness(0, 4);
            line.Place(Caps(label, size: 17));
            line.Place(Cell(value, color ?? Brown, true), 1);
            Body.Children.Add(line);
            Body.Children.Add(Rule());
        }
        Line("Ruler", state.Office(k, k.Leader) ?? "Unknown");
        Line("Marshal", state.Office(k, k.Marshal) ?? "Unknown");
        if (k.Active == true) {
            var pairs = state.ActivePairs.Where(p => p.Includes(k.Id)).ToArray();
            string Names(string status) => string.Join(", ", pairs.Where(p => p.Status == status)
                .Select(p => state.Find(p.Other(k.Id))!.Name).DefaultIfEmpty("None recorded"));
            Line("At war with", Names("War"), Wine);
            Line("Truces", Names("Truce"));
            if (pairs.Any(p => p.Status == "Unknown")) Line("Uncertain", Names("Unknown"));
        }
        Line("Your allegiance", state.Affiliation ?? "Unknown");
        if (!k.IsSupporters && state.Kingdoms.FirstOrDefault(s => s.IsSupporters) is { } supporters &&
            state.Pair(k.Id, supporters.Id) is { } pair) {
            Line("Relations", $"Towards you   {Raw(pair.From(k.Id))}     ·     Yours   {Raw(pair.From(supporters.Id))}");
        }
        if (entries[index].Save.Transfers != null) {
            var lands = places.Where(s => s.FactionId == k.Id).ToArray();
            Body.Children.Add(Link(Text(PlaceCounts(lands) + "   ›", 19, Blue, true), "Controlled settlements", () => {
                placeFilter = new() { Faction = k.Id };
                mine = false;
                placePage = 0;
                SelectPlace(null);
            }));
            foreach (var group in lands.GroupBy(s => s.Kind).OrderBy(g => g.Key == "Town" ? 0 : g.Key == "Castle" ? 1 : 2))
                Line(group.Key + (group.Count() == 1 ? "" : "s"), string.Join(", ", group.Select(s => s.Name).Order()));
        } else Body.Children.Add(Text("No settlement register for this save.", 17, Blue));
        Body.Children.Add(Caps("Latest change", size: 18));
        Ledger(k.Id, compact: true);
    }
}
