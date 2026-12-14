using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Controls.Primitives;
using static WarbandChronicle.Ink;
using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

sealed partial class JournalWindow : Window
{
    readonly string? profile;
    readonly Grid layout = Ink.Grid();
    readonly Grid frame = Ink.Grid(rows: "78,*,90");
    readonly Grid pages = Ink.Grid("32*,68*");
    readonly Grid left = Ink.Grid(rows: "Auto,Auto,*,Auto");
    readonly Grid right = Ink.Grid(rows: "*,Auto");
    readonly ScrollViewer article = Scroll(new StackPanel());
    readonly StackPanel nav = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
    readonly Grid steps = Ink.Grid("*,Auto,*");
    TextBlock player = null!, date = null!, stats = null!;
    readonly TextBlock counter = Text("", 19, Brush.Parse("#624B32"));
    readonly Button earlier, later;
    readonly Button importKey,menuKey;
    readonly StackPanel welcomeTools=new(){Orientation=Orientation.Horizontal,Spacing=26};
    Button? recordingKey;
    static readonly Lazy<Avalonia.Media.Imaging.Bitmap> Coast=new(()=>{
        using var stream=Avalonia.Platform.AssetLoader.Open(new Uri("avares://WarbandChronicle/Assets/Guide/Coast.jpg"));
        return new Avalonia.Media.Imaging.Bitmap(stream);
    });
    readonly TextBlock recordingLabel=Text("",18,Gold,true);
    readonly StackPanel footer = new() { Orientation = Orientation.Horizontal, Spacing = 8,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly Border turnPage = new() { BorderBrush = Hairline, BorderThickness = new Thickness(0,1,0,0) };
    EntryList? contents;
    readonly List<Button> sections = [];
    Journal? journal;
    RealmPage? realm;
    int index, tab, section;
    double titleSize = 46;

    bool startInRegister;
    readonly bool example;

    public JournalWindow(string? profile, bool settlements = false, bool openAtlas = false, bool example = false, bool localTitle = true)
    {
        this.profile = profile;
        this.example = example;
        local = new(profile);
        options = local.Load(out damagedSettings);
        startInRegister = settlements;
        if (settlements || openAtlas) tab = 4;
        Closed += (_, _) => { closed = true; tray?.Dispose(); ReleaseAtlas(); };
        Closing += OnClosing;
        Icon = Crest();
        Title = example ? Example.Title : "Warband Chronicle";
        Width = 1366;
        Height = 768;
        // Allow the book to fit the work area above the taskbar at 150% scaling.
        MinWidth = 520;
        MinHeight = 240;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Brush.Parse("#241611");
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Antialias);
        layout.Place(new Image { Source = BookArt.Wood, Stretch = Stretch.Fill });
        layout.Place(frame);
        frame.Place(Header(localTitle));
        var paper = new Image { Source = BookArt.Paper, Stretch = Stretch.Fill };
        Avalonia.Controls.Grid.SetColumnSpan(paper, 2);
        pages.Place(paper);
        pages.Place(left);
        pages.Place(right, 1);
        frame.Place(BookCover(pages), row: 1);
        importKey=example ? MetalKey("Leave example", () => Close()) : MetalKey("Import Save", Import);
        footer.Children.Add(importKey);
        foreach (var name in new[] { "Chronicle", "Character", "Army", "Treasury", "Realm", "Quests" }) {
            int number = sections.Count;
            var button = MetalKey(name, () => { tab = number; section = 0; RenderPage(); });
            nav.Children.Add(button);
            sections.Add(button);
        }
        footer.Children.Add(nav);
        menuKey=MetalKey("Menu",Menu);
        footer.Children.Add(menuKey);
        void Tool(string name,Action action)=>welcomeTools.Children.Add(Link(Text(name,19,Gold,true),name,action));
        Tool("Settings",Settings);
        Tool("Backups",Backups);
        Tool("About",async ()=>await Dialogs.Credits(this));
        welcomeTools.Children.Add(CreatorSupport.Link(welcome:true));
        Tool("Exit Chronicle",async ()=>await Finish());
        footer.Children.Add(welcomeTools);
        frame.Place(footer, row: 2);

        earlier = Step("‹ Earlier save", -1);
        later = Step("Later save ›", 1);
        later.HorizontalAlignment = HorizontalAlignment.Right;
        turnPage.Child = steps;
        steps.Place(earlier);
        steps.Place(counter, 1);
        steps.Place(later, 2);
        right.Place(article);
        article.SizeChanged += (_, e) => {
            if (tab == 4) realm?.FitDirectory(e.NewSize.Height);
        };
        right.Place(turnPage, row: 1);
        Content = book = new Viewbox { Child = layout, Stretch = Stretch.Uniform };
        if(example) {
            Content=null;
            exampleStage.Place(book,row:1);
            exampleStage.Place(instructions);
            AddHandler(KeyDownEvent,(_,e)=>{
                if(e.Key==Key.Escape && tourStep>=0 && ReadingBook){TourPage(-1);e.Handled=true;}
            },Avalonia.Interactivity.RoutingStrategies.Tunnel);
            Content=exampleStage;
        }
        Resize(new Size(Width, Height));
        SizeChanged += (_, e) => Resize(e.NewSize);
        KeyDown += (_, e) => {
            if(e.Key==Key.F1 && !preparing){e.Handled=true;Help();return;}
            if (preparing || !ReadingBook) return;
            if (e.Source is not TextBox && journal?.Entries.Length > 0 && e.Key is Key.Left or Key.Right) {
                Select(Math.Clamp(index + (e.Key == Key.Left ? -1 : 1), 0, journal.Entries.Length - 1));
                e.Handled = true;
            }
        };
        bool initialized = false;
        Opened += async (_, _) => {
            if (initialized) return;
            initialized = true;
            if (Screens.ScreenFromWindow(this) is { } screen) {
                Width = Math.Min(Width, screen.WorkingArea.Width / screen.Scaling - 18);
                Height = Math.Min(Height, screen.WorkingArea.Height / screen.Scaling - 48);
            }
            await Restore();
            if (!closed && !example) {
                await RestartRecording();
                local.Log("First window ready");
            }
            if (!closed && beginTour) TourPage(0);
            if (openAtlas) await OpenAtlas(null);
        };
    }

    void Resize(Size size)
    {
        if (size.Width <= 0 || size.Height <= 0) return;
        // Keep a readable spread when the working area is small at high DPI.
        double scale = Math.Min(1, Math.Min(size.Width / 1150, size.Height / 710));
        layout.Width = size.Width / scale;
        layout.Height = size.Height / scale;
        frame.Width = Math.Min(1500, layout.Width * .96);
        double spread = frame.Width - 34;
        bool compact = layout.Height < 745;
        frame.RowDefinitions[0].Height = new GridLength(compact ? 68 : 78);
        frame.RowDefinitions[2].Height = new GridLength(compact ? 74 : 90);
        turnPage.Padding = new Thickness(0, compact ? 10 : 18, 0, 0);
        left.Margin = new Thickness(spread * .32 * .09, compact ? 20 : 30);
        right.Margin = new Thickness(spread * .68 * .07, compact ? 22 : 34, spread * .68 * .17, compact ? 18 : 26);
        foreach (var button in footer.Children.OfType<Button>().Concat(sections)) {
            button.Width = (frame.Width - 68) / 8;
            if (button.Content is TextBlock caption) caption.FontSize = Math.Clamp(button.Width * .145, 18, 22);
        }
        double next = Math.Clamp(layout.Width * .035, 34, 56);
        if (Math.Abs(next - titleSize) > .5) {
            titleSize = next;
            if (ReadingBook) RenderPage();
        }
    }

    static Grid BookCover(Grid pages)
    {
        var cover = Ink.Grid();
        cover.Place(new Border {
            Background = Brush.Parse("#4E2216"), BorderBrush = Brush.Parse("#624326"),
            BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(8),
            BoxShadow = BoxShadows.Parse("0 5 14 0 #130802"),
            Child = new Border {
                BorderBrush = Brush.Parse("#D4B17A"), BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(6), Padding = new Thickness(13),
                BoxShadow = BoxShadows.Parse("inset 0 0 7 4 #180D07"),
                Child = new Border {
                    CornerRadius = new CornerRadius(5),
                    BoxShadow = BoxShadows.Parse("0 0 5 3 #1E0E05")
                }
            }
        });
        // Keep live content out of the rounded frame's nested clip layer. It
        // can apply the render target scale a second time on high-DPI captures.
        pages.Margin = new Thickness(17);
        cover.Place(pages);
        cover.Place(new Border {
            VerticalAlignment = VerticalAlignment.Bottom, Height = 5, Margin = new Thickness(17, 0, 17, 12),
            BorderThickness = new Thickness(0, 2, 0, 1), BorderBrush = Brush.Parse("#BB945F"),
            Background = Brush.Parse("#69472A"), IsHitTestVisible = false
        });
        foreach (var x in new[] { 1, -1 }) {
            foreach (var y in new[] { 1, -1 }) {
                cover.Place(new Image {
                    Source = BookArt.Corner, Width = 77, Height = 77, IsHitTestVisible = false,
                    HorizontalAlignment = x == 1 ? HorizontalAlignment.Left : HorizontalAlignment.Right,
                    VerticalAlignment = y == 1 ? VerticalAlignment.Top : VerticalAlignment.Bottom,
                    RenderTransform = new ScaleTransform(x, y),
                    Effect = new DropShadowEffect { OffsetX = x, OffsetY = 2 * y, BlurRadius = 2 }
                });
            }
        }
        return cover;
    }

    Grid Header(bool localTitle)
    {
        var header = Ink.Grid("*,Auto,*");
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 13,
            VerticalAlignment = VerticalAlignment.Center,
            Effect = new DropShadowEffect { OffsetX = 1, OffsetY = 2, BlurRadius = 3 } };
        if (localTitle && !example && BookArt.LocalLogo() is { } logo)
            brand.Children.Add(new Image { Source = logo, Width = 186, Height = 54, Stretch = Stretch.Uniform });
        else {
            brand.Children.Add(BookArt.Crest());
            brand.Children.Add(Caps("Warband", Gold, 29, 1.7));
        }
        brand.Children.Add(new Border { Width = 1, Height = 46, Background = Brush.Parse("#AC885C") });
        brand.Children.Add(Caps("Chronicle", Gold, 34, 3));
        brand.Margin = new Thickness(24,0);
        header.Place(brand, 1);
        foreach (int col in new[] { 0, 2 }) {
            header.Place(new Border { Height = 4, BoxShadow = BoxShadows.Parse("0 1 3 0 #0B0502"),
                Background = new LinearGradientBrush {
                    StartPoint = RelativePoint.TopLeft, EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                    GradientStops = [new(Color.Parse("#FFF2C0"), 0), new(Color.Parse("#977546"), .14),
                        new(Color.Parse("#49321E"), .47), new(Color.Parse("#C09866"), .86), new(Color.Parse("#493421"), 1)]
                }
            }, col);
        }
        var help=MetalKey("How it works",Help,19);
        help.HorizontalAlignment=HorizontalAlignment.Right;
        help.Width=169;
        ToolTip.SetTip(help,"How it works   ·   F1");
        header.Place(help,2);
        if(!example){
            var status=recordingKey=Link(recordingLabel,"Recording and review",RecordingMenu);
            status.Background=Brush.Parse("#3C2418");
            status.Padding=new Thickness(9,4);status.MaxWidth=256;
            status.HorizontalAlignment=HorizontalAlignment.Left;status.VerticalAlignment=VerticalAlignment.Center;
            header.Place(status);
            recordingLabel.Text="Automatic recording off";
        }
        else {
            var badge=Text("Example campaign  ·  Tour  ›",19,Gold,true);
            badge.Background=Brush.Parse("#452416");
            badge.Padding=new Thickness(9,4);
            badge.HorizontalAlignment=HorizontalAlignment.Left;
            tourBadge=Link(badge,"Take a quick tour",()=>TourPage(0));
            header.Place(tourBadge);
        }
        return header;
    }

    Button Step(string name, int direction) =>
        Link(Text(name, 19, Wine, true), name, () => Select(index + direction));

    async Task Load(string? label, long? tip = null, int? position = null)
    {
        frame.IsEnabled = false;
        try {
            var data = await Task.Run(() => Journal.Read(profile, label, tip));
            if (closed || exit)return;
            if (data.Entries.Length == 0 && data.Tips.Length > 1) {
                var chosen = await Dialogs.SelectTip(this, data.Tips);
                if (chosen != null) data = await Task.Run(() => Journal.Read(profile, data.Label, chosen.Id));
                else if (journal != null) return;
            }
            ReleaseAtlas();
            journal = data;
            ShowJournal(position);
        } catch (Exception e) {
            local.Log("History",e);
            if (!closed) await Dialogs.Message(this, "Campaign history", PlayerMessages.History(e));
        } finally {
            frame.IsEnabled = true;
        }
    }

    async void Campaigns()
    {
        if (journal == null) return;
        var result = await Dialogs.SelectCampaign(this, journal.Campaigns,profile);
        if (result != null) await Load(result.Campaign);
    }

    async void Timelines()
    {
        if (journal == null) return;
        var result = await Dialogs.SelectTip(this, journal.Tips);
        if (result != null) await Load(journal.Label, result.Id);
    }

    void Import() => DiscoverSaves();

    async void DiscoverSaves() => await FindSave(null);

    async Task FindSave(string? candidate)
    {
        if(journal==null || example)return;
        try {
            var finder=new DiscoveryWindow(options,candidate);
            var choice=await finder.ShowDialog<SaveChoice?>(this);
            if(finder.ExampleRequested){Explore();return;}
            if(finder.BackupsRequested){Backups();return;}
            if(choice==null || closed)return;
            var result=await new ImportWindow(profile,journal,choice).ShowDialog<ImportResult?>(this);
            if(candidate!=null && result!=null)latest="";
            await Imported(result);
            RefreshRecording();
        } catch(Exception e){await Error(e);}
    }

    async Task Imported(ImportResult? result)
    {
        if (result == null) return;
        if (result.Imported) await Load(result.Campaign, result.SnapshotId);
        else if (result.CharacterUpdated == true || result.NoblesUpdated == true || result.RealmUpdated == true || result.SettlementsUpdated == true || result.StoresUpdated == true) {
            if (journal!=null && journal.Label == result.Campaign && journal.Entries.Length > 0)
                await Load(journal.Label, journal.Entries[^1].Info.Id, index);
            await Dialogs.Message(this, "Details restored",
                $"The missing details have been restored in “{result.Campaign}”.");
        }
        else await Dialogs.Message(this, "Already in the journal", $"This save has already been added to “{result.Campaign}”. Choose a later save to see what changed.");
    }

    void ShowJournal(int? position = null)
    {
        if (journal == null) return;
        realm = null;
        left.Children.Clear();
        contents = null;
        var entries = journal.Entries;
        var empty = entries.Length == 0;
        bool welcomePage=empty && journal.Campaigns.Count==0 && !example;
        welcomeTools.IsVisible=welcomePage;
        menuKey.IsVisible=!welcomePage;
        RefreshRecording();
        nav.IsVisible = !empty;
        turnPage.IsVisible = !empty;
        importKey.IsVisible=!empty || example;
        article.VerticalAlignment=empty && journal.Campaigns.Count==0?VerticalAlignment.Center:VerticalAlignment.Stretch;
        if (empty) {
            bool first = journal.Campaigns.Count == 0;
            bool chooseBranch = journal.Tips.Length > 1;
            if(first){
                // Let the map yield space before the privacy note can be clipped.
                var start=Ink.Grid(rows:"Auto,Auto,*,Auto,Auto,Auto");
                start.VerticalAlignment=VerticalAlignment.Center;
                start.MaxHeight=520;
                var seal=BookArt.Crest();seal.Width=48;seal.Height=57;
                start.Place(seal);
                void Centre(string line,double size,IBrush brush,bool strong=false) {
                    var t=Text(line,size,brush,strong);
                    t.TextAlignment=TextAlignment.Center;
                    t.Margin=new Thickness(0,8,0,8);
                    start.Place(t,row:start.Children.Count);
                }
                Centre("Your adventures in Calradia, remembered.",23,Wine,true);
                var map=new Image{Source=Coast.Value,MaxHeight=183,Stretch=Stretch.Uniform};
                start.Place(new Border{
                    BorderBrush=Brush.Parse("#92612F"),BorderThickness=new Thickness(2),Padding=new Thickness(2),
                    HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
                    Child=map},row:2);
                Centre("The Reed Coast   ·   Example map",17,Brown,true);
                start.Place(DoubleRule(),row:4);
                Centre("Your saves stay on this computer. Chronicle leaves the originals untouched.",18,Brown);
                left.Place(start,row:2);
                var welcome=new StackPanel{Spacing=13,Margin=new Thickness(0,0,18,8)};
                welcome.Children.Add(Heading("Welcome to Warband Chronicle",40));
                welcome.Children.Add(Text("Open a Warband save to follow your campaign, from your first recruits to the rise and fall of kingdoms.",22));
                welcome.Children.Add(Flourish());
                var find=Dialogs.Primary("Find my saves",DiscoverSaves);find.Width=325;
                welcome.Children.Add(find);
                var explore=Dialogs.ActionButton("Explore an example campaign",Explore);explore.Width=325;
                welcome.Children.Add(explore);
                welcome.Children.Add(Text("Try the example without opening a save of your own.",19,Blue,true));
                // Scale this spread in place so maximizing and restoring keeps the same focus.
                void FitWelcome() {
                    double scale=Math.Clamp(Math.Min((layout.Width-1366)/500,(left.Bounds.Height-500)/220),0,1);
                    map.MaxHeight=183+68*scale;
                    welcome.Spacing=13+7*scale;
                    foreach(var key in new[]{find,explore}) {
                        key.Width=325+76*scale;
                        key.Height=48+16*scale;
                        ((TextBlock)key.Content!).FontSize=18+4*scale;
                    }
                }
                FitWelcome();
                void Resized(object? sender,SizeChangedEventArgs e)=>FitWelcome();
                left.SizeChanged+=Resized;
                welcome.DetachedFromVisualTree+=(_,_)=>left.SizeChanged-=Resized;
                article.Content=welcome;article.ScrollToHome();
                return;
            }
            left.Place(Caps("Native campaign"));
            left.Place(Text("Open a chronicle", 30, strong: true), row: 1);
            var action = chooseBranch ? "Choose a timeline" : "Choose a campaign";
            var open = Link(Text(action, 20, Wine, true), action, chooseBranch ? Timelines : Campaigns);
            left.Place(open, row: 2);
            var intro = new StackPanel();
            intro.Children.Add(Heading("Warband Chronicle", titleSize));
            intro.Children.Add(Text(chooseBranch ? "This campaign has several timelines. Choose an ending to see the saves that led to it." : "Choose a campaign to open its journal."));
            article.Content = intro;
            return;
        }

        var heading = new StackPanel();
        var campaign = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        var caption = Caps(example ? "Fictional example" : "Native campaign  ▾");
        caption.TextAlignment = TextAlignment.Center;
        campaign.Children.Add(caption);
        player = Text(entries[^1].Info.Player, 34, strong: true);
        player.MaxLines = 1;
        player.TextTrimming = TextTrimming.CharacterEllipsis;
        player.TextAlignment = TextAlignment.Center;
        campaign.Children.Add(player);
        if (example) heading.Children.Add(campaign);
        else {
            var choose = Link(campaign, "Choose campaign", Campaigns);
            choose.Classes.Add("choice");
            choose.HorizontalAlignment = HorizontalAlignment.Stretch;
            choose.HorizontalContentAlignment = HorizontalAlignment.Center;
            ToolTip.SetTip(choose, $"Choose campaign · {journal.Label}");
            heading.Children.Add(choose);
        }
        if (journal.Tips.Length > 1) {
            var timeline = Link(Caps("Choose timeline  ▾", Blue, 17), "Choose timeline", Timelines);
            timeline.HorizontalAlignment = HorizontalAlignment.Center;
            heading.Children.Add(timeline);
        }
        heading.Children.Add(new Border { Height = 11 });
        heading.Children.Add(DoubleRule());
        left.Place(heading);
        date = Text("", 22, Brush.Parse("#53351B"), true);
        date.TextAlignment = TextAlignment.Center;
        date.Margin = new Thickness(0, 10, 0, 8);
        left.Place(date, row: 1);
        contents = new EntryList(entries, Select);
        left.Place(contents, row: 2);
        stats = Text("", 19);
        stats.Margin = new Thickness(0, 11, 0, 0);
        stats.TextAlignment = TextAlignment.Center;
        var end = new StackPanel();
        end.Children.Add(DoubleRule());
        end.Children.Add(stats);
        left.Place(end, row: 3);
        Select(position ?? entries.Length - 1);
    }

    // Use a whole number of entries, even after resizing. A long ancestry only
    // needs controls for the visible page. The scrollbar moves in records.
    sealed class EntryList : Grid
    {
        readonly StackPanel rows = new();
        readonly ScrollBar bar = new() { Orientation = Orientation.Vertical, SmallChange = 1 };
        readonly Entry[] path;
        readonly Action<int> select;
        readonly bool dates;
        int visible, top = -1, current;

        internal EntryList(Entry[] path, Action<int> select)
        {
            this.path = path;
            this.select = select; // Rebuild the visible rows once the final page size is known.
            dates = path[0].Info.CampaignDate != path[^1].Info.CampaignDate;
            Margin = new Thickness(-12, 0, 0, 8);
            ColumnDefinitions = new ColumnDefinitions("*,Auto");
            this.Place(rows);
            this.Place(bar, 1);
            bar.ValueChanged += (_, _) => Display((int)Math.Round(bar.Value));
            PointerWheelChanged += (_, e) => {
                if (!bar.IsVisible || e.Delta.Y == 0) return;
                bar.Value -= Math.Sign(e.Delta.Y);
                e.Handled = true;
            };
        }

        // SizeChanged fires after arrange. Replacing the buttons then leaves
        // them at zero size until another layout pass (including on first render).
        protected override Size MeasureOverride(Size availableSize)
        {
            int count = double.IsFinite(availableSize.Height)
                ? Math.Max(1, (int)((availableSize.Height - 2) / 87)) : 1;
            if (count != visible) {
                visible = count;
                bar.IsVisible = path.Length > count;
                bar.Maximum = Math.Max(0, path.Length - count);
                bar.ViewportSize = bar.LargeChange = count;
                Reveal(current);
            }
            return base.MeasureOverride(availableSize);
        }

        internal void Reveal(int index)
        {
            current = index;
            if (visible == 0) return;
            bar.Value = Math.Clamp(top, Math.Max(0, index - visible + 1), Math.Min(index, (int)bar.Maximum));
            Display((int)bar.Value, true);
        }

        void Display(int start, bool refresh = false)
        {
            if (visible == 0 || (top == start && !refresh)) return;
            top = start;
            rows.Children.Clear();
            for (int i = top; i < Math.Min(top + visible, path.Length); i++) {
                int item = i;
                var entry = path[i];
                string name = $"{Entry.Date(entry.Info)}  {entry.Info.CampaignTime}   {entry.Heading}";
                var b = Link(EntryLabel(entry, i == current, dates), name, () => select(item));
                b.HorizontalAlignment = b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                b.Classes.Add("choice");
                ToolTip.SetTip(b, name);
                rows.Children.Add(b);
            }
            var rule = Rule();
            rule.Margin = new Thickness(12, 0, 0, 0);
            rows.Children.Add(rule);
        }
    }

    static Control EntryLabel(Entry entry, bool active, bool dates)
    {
        var row = Ink.Grid();
        var panel = new StackPanel { Margin = new Thickness(38, 5, 4, 5) };
        var selected = Brush.Parse("#6E1A10");
        var clock = Caps((dates ? Entry.Date(entry.Info) + "   " : "") + entry.Info.CampaignTime,
            active ? selected : Wine, 16, 1);
        clock.FontFeatures = [FontFeature.Parse("lnum")];
        clock.MaxLines = 1;
        clock.TextTrimming = TextTrimming.CharacterEllipsis;
        panel.Children.Add(clock);
        var title = Text(entry.Heading, 21, active ? selected : Blue, true, 26);
        title.MaxLines = 2;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        panel.Children.Add(title);
        var rule = new Border { Margin = new Thickness(12, 0, 0, 0), Child = panel,
            BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = Hairline };
        row.Place(rule);
        if (active) {
            rule.Background = new LinearGradientBrush {
                StartPoint = RelativePoint.TopLeft, EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops = [new(Colors.Transparent, 0), new(Color.Parse("#40A86120"), .5), new(Colors.Transparent, 1)]
            };
            row.Place(new Image { Source = BookArt.Seal, Width = 36, Height = 36, Margin = new Thickness(2,3,0,0),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center });
        }
        return row;
    }

    void Select(int selected)
    {
        if (journal == null || selected < 0 || selected >= journal.Entries.Length) return;
        index = selected;
        var s = journal.Entries[index].Info;
        player.Text = s.Player;
        ToolTip.SetTip(player, s.Player);
        date.Text = Entry.Date(s);
        stats.Text = $"Level {Digits(s.Level)}   ·   {Digits(s.Experience)} XP\nHealth   {Decimal(s.Health)} / {Digits(s.MaxHealth)}";
        contents?.Reveal(index);
        earlier.IsEnabled = index > 0;
        later.IsEnabled = index < journal.Entries.Length - 1;
        counter.Text = $"Save {Digits(index + 1)} of {Digits(journal.Entries.Length)}";
        RenderPage();
    }

    void RenderPage()
    {
        if (journal == null || journal.Entries.Length == 0) return;
        for (int i = 0; i < sections.Count; i++)
            sections[i].Classes.Set("selected", i == tab);
        if (tab == 4) {
            realm ??= new RealmPage(this, profile, article.ScrollToHome, OpenAtlas);
            if (startInRegister) {
                realm.OpenSettlements();
                startInRegister = false;
            }
            realm.FitDirectory(article.Bounds.Height);
            article.Content = realm.Body;
            realm.Show(journal.Entries, index);
        } else {
            article.Content = Pages.Render(journal.Entries, index, tab, titleSize, section,
                choice => { section = choice; RenderPage(); });
        }
        article.ScrollToHome();
        if(example)ObserveTour();
    }
}
