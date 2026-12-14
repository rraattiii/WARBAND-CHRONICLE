using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

using Avalonia.Media.Imaging;
using Avalonia.Threading;
using static WarbandChronicle.Ink;
using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

sealed partial class AtlasView : UserControl
{
    internal const double PageWidth = 1360, PageHeight = 800;
    readonly Timeline real, demo;
    readonly Action<Settlement?, bool>? returnToBook;
    readonly ScrollViewer register;
    readonly Relief map;
    readonly bool terrain;
    readonly StackPanel ledger = new(), details = new();
    readonly StackPanel registerRows = new();
    KingdomRow[]? currentRows;
    readonly record struct KingdomRow(Kingdom Kingdom, bool Highlighted,
        (int Count,int Change) Towns, (int Count,int Change) Castles, (int Count,int Change) Villages);
    internal readonly TimeRail Rail;
    readonly TextBlock position=Text("",17,Gold,true,23);
    readonly TextBlock notice=Text("",16,Gold,true,23);
    int[] events=[];
    readonly StackPanel displayKeys=new() { Orientation=Orientation.Horizontal, Spacing=10, HorizontalAlignment=HorizontalAlignment.Center };
    internal ChangeDisplay Display { get; private set; }
    internal Transfer[] VisibleChanges { get; private set; }=[];
    readonly Button previousChange,nextChange,filter,speed;
    static readonly double[] Rates=[.5,1,2,4];
    int rate=1;
    internal bool ChangesOnly {get;private set;}
    internal double Speed=>Rates[rate];
    readonly TextBlock hint = Text("",17,Gold,true);
    readonly Grid sheet = Ink.Grid("856,*");
    readonly Grid stage = Ink.Grid(rows:"54,668,78");
    readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromSeconds(3) };
    readonly Button play, earlier, later;
    internal readonly Chart Chart;
    internal Timeline Path { get; private set; }
    internal int FrameIndex { get; private set; }
    internal bool Playing => clock.IsEnabled;
    internal Sheet Current => Path.Last<0 ? Sheet.Empty : Path.Sheets[FrameIndex];
    string? chosen;
    int? focus;
    string? fact;
    static readonly IBrush Leather = Brush.Parse("#502415");
    static readonly IBrush Trim = Brush.Parse("#B9955F");

    public AtlasView(Timeline history, Relief map, int start=0, Action<Settlement?, bool>? back=null,
                     Timeline? example=null)
    {
        real=history;
        demo=example ?? new(true,[]);
        returnToBook=back;
        this.map=map;
        terrain=map.HasTerrain;
        Focusable=true;
        var background = new ImageBrush(BookArt.Wood) { Stretch = Stretch.Fill };
        stage.Width = PageWidth;stage.Height = PageHeight;
        Content = new Grid {
            Background=background,
            Children={new Viewbox { Child=stage,Stretch=Stretch.Uniform, HorizontalAlignment=HorizontalAlignment.Center,
                VerticalAlignment=VerticalAlignment.Center }}
        };
        stage.Place(HeadingBar());
        Path = demo;
        Chart = new Chart(Select, v=>hint.Text = v ?? fact, Stop);
        sheet.Place(new Image { Source = BookArt.DialogPaper, Stretch=Stretch.Fill },1);
        sheet.Place(new Border { Background = new LinearGradientBrush {
            StartPoint=RelativePoint.TopLeft, EndPoint=new RelativePoint(1,0,RelativeUnit.Relative),
            GradientStops=[new(Color.Parse("#B0452008"),0),new(Color.Parse("#299B5828"),.045),
                new(Color.Parse("#02FFFBCE"),.16),new(Color.Parse("#02FFFBCE"),.94),new(Color.Parse("#4C703B0D"),1)] } },1);
        sheet.Place(Chart);
        var edge = new Border { BorderBrush=Brush.Parse("#7D5427"),BorderThickness=new Thickness(1),
            Margin = new Thickness(6),IsHitTestVisible=false };
        sheet.Place(edge);
        var page=Ink.Grid(rows:"*,Auto");
        page.Margin=new Thickness(22,9,20,7);
        // Keep unchanged kingdom controls attached during timeline and selection updates.
        register=Scroll(new StackPanel { Children={ledger, registerRows, details} });
        register.Margin=new Thickness(0,0,0,5);
        page.Place(register);
        page.Place(Legend(),row:1);
        sheet.Place(page,1);
        sheet.Place(FindPanel());
        var cover = Ink.Grid();
        cover.Margin = new Thickness(15,0);
        cover.Place(new Border { Background=Leather, BorderBrush=Trim, BorderThickness=new Thickness(2),
            BoxShadow=BoxShadows.Parse("0 3 8 0 #130802, inset 0 0 8 4 #200D06"),CornerRadius=new CornerRadius(7) });
        cover.Place(new Border { BorderBrush=Trim,BorderThickness=new Thickness(1),Margin=new Thickness(16) });
        // Keep the live sheet out of the rounded frame's extra drawing layer.
        // Nested layers can apply the render target DPI twice on scaled captures.
        sheet.Margin=new Thickness(17);
        cover.Place(sheet);
        foreach (var x in new[]{1,-1}) foreach (var y in new[]{1,-1})
            cover.Place(new Image { Source=BookArt.Corner, Width=65,Height=65,
                HorizontalAlignment=x==1 ? HorizontalAlignment.Left : HorizontalAlignment.Right,
                VerticalAlignment=y==1 ? VerticalAlignment.Top : VerticalAlignment.Bottom,
                RenderTransform=new ScaleTransform(x,y), IsHitTestVisible=false });
        stage.Place(cover,row:1);

        var foot=Ink.Grid("120,115,*,115,94");
        foot.Margin=new Thickness(25,3,25,5);
        play=KeyButton("Play",Toggle);play.Classes.Add("selected");
        earlier=KeyButton("‹ Earlier",()=>Go(FrameIndex-1));
        later=KeyButton("Later ›",()=>Go(FrameIndex+1));
        speed=KeyButton("1×",CycleSpeed);speed.Width=82;
        ToolTip.SetTip(speed,"Playback speed");
        foot.Place(play);foot.Place(earlier,1);
        foot.Place(later,3);foot.Place(speed,4);
        var middle=Ink.Grid(rows:"25,*");
        middle.Margin=new Thickness(12,0);
        var line=Ink.Grid("*,Auto,Auto,Auto,Auto");
        line.Place(position);
        line.Place(notice,1);
        Button HistoryKey(string label,Action action) {
            var text=Text(label,16,Gold,true,22);
            text.Margin=new Thickness(8,0);
            return Link(text,label,action);
        }
        previousChange=HistoryKey("‹ Previous change",()=>Jump(-1));
        filter=HistoryKey("Changes only",FilterChanges);
        nextChange=HistoryKey("Next change ›",()=>Jump(1));
        line.Place(previousChange,2);line.Place(filter,3);line.Place(nextChange,4);
        middle.Place(line);
        Rail=new TimeRail(i=>Go(i)) { Cursor=new Cursor(StandardCursorType.Hand) };
        middle.Place(Rail,row:1);
        foot.Place(middle,2);
        stage.Place(foot,row:2);
        clock.Tick+=(_,_)=>Advance();
        DetachedFromVisualTree+=(_,_)=>clock.Stop();
        AddHandler(KeyDownEvent,(_,e)=>{
            if(finder.IsVisible) { FindKey(e);return; }
            if(e.Key==Key.F && e.KeyModifiers.HasFlag(KeyModifiers.Control)) { Find();e.Handled=true;return; }
            switch(e.Key) {
                case Key.Space when e.Source is not Button: Toggle(); break;
                case Key.Left: Go(FrameIndex-1); break;
                case Key.Right: Go(FrameIndex+1); break;
                case Key.Home: Go(0); break;
                case Key.End: Go(Path.Sheets.Length-1); break;
                case Key.Add: case Key.OemPlus: Chart.Magnify(1.25); break;
                case Key.Subtract: case Key.OemMinus: Chart.Magnify(.8); break;
                case Key.Escape:
                    if(returnToBook!=null) Leave();
                    else { Stop(); focus=null; chosen=null; Paint(); }
                    break;
                default: return;
            }
            e.Handled = true;
        },Avalonia.Interactivity.RoutingStrategies.Tunnel);
        LoadTimeline(real.Last<0 && demo.Last>=0 ? demo : real,start);
    }

    internal void Resume(int at, string? code)
    {
        if(at!=FrameIndex)Go(at);
        if(code!=null && Current.Index.TryGetValue(code,out var place))Select(place);
    }

    internal void Leave(Settlement? place=null, bool holder=false)
    {
        Stop();
        CloseFind();
        returnToBook?.Invoke(place,holder);
    }

    static Button KeyButton(string label, Action action)
    {
        var b = MetalKey(label,action,20);
        b.Width=110;b.Height=44;
        b.VerticalAlignment=VerticalAlignment.Center;
        return b;
    }

    internal Action? PlayStarted {get;set;}
    internal Action? OpenGuide {get;set;}
    Control HeadingBar()
    {
        var header = Ink.Grid("Auto,*,Auto");
        header.Margin=new Thickness(28,0);
        var title = new StackPanel { Orientation=Orientation.Horizontal, Spacing=11, VerticalAlignment=VerticalAlignment.Center,
            Effect=new DropShadowEffect { OffsetX=1,OffsetY=2,BlurRadius=3 } };
        var crest=BookArt.Crest();crest.Width=29;crest.Height=38;
        title.Children.Add(crest);
        if(returnToBook==null) title.Children.Add(Caps("Warband Chronicle",Gold,25,1.6));
        else title.Children.Add(Link(Text("‹ Back to book",21,Gold,true),"Back to book",()=>Leave()));
        title.Children.Add(Text("✦",15,Trim));
        title.Children.Add(Caps("Atlas of Calradia",Gold,23,1.4));
        header.Place(title);
        var line = Ink.Grid("*,Auto,*");
        line.Margin=new Thickness(18,0);
        line.Place(new Border { Height=2, Background=Trim });
        hint.Margin=new Thickness(16,0);
        hint.MaxWidth=432;hint.TextTrimming=TextTrimming.CharacterEllipsis;hint.TextWrapping=TextWrapping.NoWrap;
        line.Place(hint,1);
        line.Place(new Border { Height=2, Background=Trim },2);
        header.Place(line,1);
        var zoom = new StackPanel { Orientation=Orientation.Horizontal, Spacing=14,VerticalAlignment=VerticalAlignment.Center };
        void Tool(string label,string help,Action action) {
            var button=Link(Text(label,label.Length>1 ? 18 : 25,Gold,true),help,action);
            ToolTip.SetTip(button,help);
            zoom.Children.Add(button);
        }
        if(returnToBook!=null)Tool("How it works","How it works",()=>{Stop();OpenGuide?.Invoke();});
        Tool("Find","Find settlement",Find);
        Tool("−","Zoom out",()=>Chart.Magnify(.75));
        Tool("Reset view","Reset view",()=>{Stop();focus=null;Chart.Magnify(0);Paint();});
        Tool("+","Zoom in",()=>Chart.Magnify(1.4));
        header.Place(zoom,2);
        return header;
    }

    internal void Switch(bool synthetic)
    {
        LoadTimeline(synthetic ? demo : real);
    }

    internal void LoadTimeline(Timeline path,int start=0)
    {
        Stop();
        CloseFind();
        Path=path;
        Display=ChangeDisplay.All;
        events=Path.Events;
        ChangesOnly=false;
        focus=null;chosen=null;
        Chart.Magnify(0);
        Go(start);
    }

    int EndIndex => ChangesOnly && events.Length>0 ? events[^1] : Path.Last;

    void DisplayChanges(ChangeDisplay mode)
    {
        Display=mode;
        events=Path.Matching(mode);
        if(events.Length==0) ChangesOnly=false;
        Stop();
        Paint();
    }

    Transfer[] MatchingChanges() => Current.Changes
        .Where(c=>Display==ChangeDisplay.Kingdom ? c.Kingdom!=null :
            Display!=ChangeDisplay.Holder || c.Holder!=null)
        .OrderByDescending(c=>c.Kingdom!=null)
        .ThenByDescending(c=>c.Kind=="Town").ThenByDescending(c=>c.Kind=="Castle").ToArray();

    static void Caption(Button button,string text)
    {
        ((TextBlock)button.Content!).Text=text;
        Avalonia.Automation.AutomationProperties.SetName(button,text);
    }

    internal void Stop()
    {
        clock.Stop();
        Caption(play,Path.Last>0 && FrameIndex>=EndIndex ? "Replay" : "Play");
    }

    internal void CycleSpeed()
    {
        rate=(rate+1)%Rates.Length;
        clock.Interval=TimeSpan.FromSeconds(3/Speed);
        Caption(speed,Decimal(Speed,"0.#")+"×");
    }

    internal void FilterChanges()
    {
        if(events.Length==0)return;
        ChangesOnly=!ChangesOnly;
        if(FrameIndex>=EndIndex) Stop();
        TimelineStrip();
    }

    internal void Jump(int direction) => Go(Timeline.Change(events,FrameIndex,direction));
    internal void Toggle()
    {
        if(Playing) {Stop();return;}
        if(Path.Last<1)return;
        CloseFind();
        if(FrameIndex>=EndIndex) Go(0);
        Caption(play,"Pause");
        clock.Start();
        PlayStarted?.Invoke();
    }
    internal void Advance()
    {
        if(!Playing)return;
        Go(ChangesOnly ? Timeline.Change(events,FrameIndex,1) : FrameIndex+1,true);
    }

    internal void Go(int n,bool autoplay=false)
    {
        if(finder.IsVisible)CloseFind();
        FrameIndex=Math.Clamp(n,0,Math.Max(0,Path.Last));
        if(!autoplay || FrameIndex>=EndIndex) Stop();
        if(focus!=null && !Current.Locations.Any(s=>s.FactionId==focus))focus=null;
        var changes=MatchingChanges();
        var biggest=changes.FirstOrDefault();
        if(biggest!=null && focus==null)chosen=biggest.Code;
        if(chosen==null || !Current.Index.ContainsKey(chosen))
            chosen=Current.Locations.Where(s=>s.Kind=="Town" && Relief.Located(s)).MinBy(s=>s.X*s.X+s.Y*s.Y)?.Code;
        if(chosen!=null && biggest!=null && focus==null) Chart.Reveal(Current.Index[chosen]);
        Paint(changes);
    }

    internal static string Summary(Sheet page,int index)
    {
        if(page.Locations.Length==0)return "No settlement information for this save.";
        if(index==0)return "First recorded save.";
        int total=page.Changes.Length;
        if(total==0)return "No changes of rule or ownership.";
        int rule=page.Changes.Count(t=>t.Kingdom!=null);
        if(total==1) {
            var t=page.Changes[0];
            return rule==1 ? $"{t.Name} changed kingdoms." :
                t.To==null ? $"{t.Name} lost its holder." : $"{t.Name} has a new holder.";
        }
        return rule==total ? $"{total} settlements changed kingdoms." :
            rule==0 ? $"Holders changed at {total} settlements." : $"Rule or ownership changed at {total} settlements.";
    }

    void Paint(Transfer[]? changes=null)
    {
        earlier.IsEnabled=FrameIndex>0;
        later.IsEnabled=FrameIndex<Path.Sheets.Length-1;
        play.IsEnabled=Path.Sheets.Length>1;
        fact=Path.Last<0 ? "No saves recorded." : Summary(Current,FrameIndex);
        if(FrameIndex>0 && Path.Events.Length==0 && Current.Locations.Length>0)
            fact=$"{Count(Current.Locations.Length,"settlement")}   ·   {Count(Current.Kingdoms.Count(k=>k.Active==true),"active kingdom")}";
        if(FrameIndex>0 && Path.Sheets[FrameIndex-1].Locations.Length==0) fact="No earlier settlement information.";
        VisibleChanges=changes ?? MatchingChanges();
        if(Display is ChangeDisplay.Kingdom or ChangeDisplay.Holder && FrameIndex>0 &&
            Current.Locations.Length>0 && Path.Sheets[FrameIndex-1].Locations.Length>0)
            fact=$"{(Display==ChangeDisplay.Kingdom?"Kingdom":"Holder")} changes at {Count(VisibleChanges.Length,"settlement")}.";
        foreach(var key in displayKeys.Children.OfType<Button>()) {
            var text=(TextBlock)key.Content!;
            bool active=(ChangeDisplay)key.Tag! == Display;
            text.Foreground=active ? Wine : Blue;
            text.TextDecorations=active ? TextDecorations.Underline : null;
        }
        Chart.Load(Current,map.Draw(Current,focus),chosen,focus,Display);
        register.ScrollToHome();
        ledger.Children.Clear();
        details.Children.Clear();
        TimelineStrip();
        if(Path.Last<0) {
            registerRows.Children.Clear();
            currentRows=null;
            ledger.Children.Add(Heading("My campaign",27));
            ledger.Children.Add(Text("No saves recorded. Open a campaign with settlement records to see its history.",19));
            if(demo.Last>=0) ledger.Children.Add(Link(Text("Example campaign",19,Blue,true),"Example campaign",()=>Switch(true)));
            return;
        }
        if(demo.Last>=0 && real.Last>=0) {
            var tabs=Sections(["My campaign","Example campaign"],Path.Synthetic?1:0,i=>Switch(i==1));
            tabs.HorizontalAlignment=HorizontalAlignment.Center;
            ledger.Children.Add(tabs);
        } else if (returnToBook==null) ledger.Children.Add(Caps(Path.Synthetic?"Example campaign":"My campaign"));
        var title = Ink.Grid("*,Auto");
        title.Margin=new Thickness(0);
        var date=Heading(Date(Current.Info.CampaignDate),29);
        date.Margin=new Thickness(0);
        title.Place(date);
        title.Place(Text(Current.Info.CampaignTime,21,Blue,true),1);
        ledger.Children.Add(title);
        ledger.Children.Add(DoubleRule());
        Kingdoms();
        Detail();
    }

    void Kingdoms()
    {
        // Reuse the last set of ledger controls on holder-only changes and
        // settlement selection. The previous counts also affect the visible deltas.
        var previous=FrameIndex>0 ? Path.Sheets[FrameIndex-1].Locations : [];
        var totals=Current.Locations.CountBy(s=>(s.FactionId,s.Kind)).ToDictionary();
        var prior=previous.CountBy(s=>(s.FactionId,s.Kind)).ToDictionary();
        (int,int) CountKind(int id,string kind) {
            int count=totals.GetValueOrDefault((id,kind));
            return (count,previous.Length==0 ? 0 : count-prior.GetValueOrDefault((id,kind)));
        }
        var rows=Current.Kingdoms.Where(k=>k.Listed && Current.Locations.Any(s=>s.FactionId==k.Id))
            .Select(k=>new KingdomRow(k,focus==k.Id,CountKind(k.Id,"Town"),CountKind(k.Id,"Castle"),CountKind(k.Id,"Village"))).ToArray();
        if(currentRows!=null && currentRows.SequenceEqual(rows))return;
        currentRows=rows;
        registerRows.Children.Clear();
        const string widths = "*,60,66,68";
        bool crowded=rows.Length>=7;
        var header = Ink.Grid(widths);
        header.Margin=new Thickness(0,3,0,2);
        string[] names=["Kingdom","Towns","Castles","Villages"];
        for(int j=0;j<4;j++) {
            var t=Caps(names[j],size:16);
            if (j>0) t.TextAlignment=TextAlignment.Center;
            header.Place(t,j);
        }
        registerRows.Children.Add(header);
        registerRows.Children.Add(Rule());
        foreach(var (k,highlighted,towns,castles,villages) in rows) {
            var row=Ink.Grid(widths);
            row.Margin=new Thickness(0,crowded ? 0 : 1);
            var name=Ink.Grid("24,*");
            name.Place(new Avalonia.Controls.Shapes.Path {
                Data=Geometry.Parse("M1 1H18V11Q18 17 9.5 22Q1 17 1 11Z"),
                Stroke=Brown,StrokeThickness=1.35,Fill=Chart.Pigment(k.Colour),Width=21,Height=24,
                HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center });
            var label = k.Name.StartsWith("Kingdom of ",StringComparison.Ordinal) ? k.Name[11..] : k.Name;
            name.Place(Text(label,17,highlighted?Wine:Blue,true,23),1);
            row.Place(name);
            int column=0;
            foreach (var (count,diff) in new[]{towns,castles,villages}) {
                var value=Text(Digits(count),17,Brown,true,23);
                if(diff!=0) value.Inlines!.Add(new Avalonia.Controls.Documents.Run(" ("+Signed(diff)+")") {
                    FontSize=14, Foreground=diff>0 ? Brush.Parse("#2B5626") : Wine
                });
                value.FontFeatures=Figures;
                value.TextAlignment=TextAlignment.Center;
                row.Place(value,++column);
            }
            var b=Link(row,k.Name,()=>Highlight(k.Id));
            b.HorizontalAlignment=b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            if(highlighted)b.Background=Brush.Parse("#26973C12");
            ToolTip.SetTip(b,"Highlight "+k.Name);
            registerRows.Children.Add(b);
            registerRows.Children.Add(Rule());
        }
        if(focus==null) {
            var divider=crowded ? (Control)DoubleRule() : Flourish();
            divider.Margin=new Thickness(0,3,0,0);
            registerRows.Children.Add(divider);
        }
    }

    internal string? Chosen => chosen;
    internal int? FocusedKingdom => focus;

    internal void Select(Settlement s)
    {
        Stop();
        focus=null;
        chosen=s.Code;
        Chart.Reveal(s);
        Paint();
    }

    internal void Highlight(int id)
    {
        Stop();
        focus=focus==id ? null:id;
        if(focus!=null && (chosen==null || Current.Index[chosen].FactionId!=id))
            chosen=Current.Locations.Where(s=>s.FactionId==id).OrderByDescending(s=>s.Kind=="Town").FirstOrDefault()?.Code;
        Paint();
    }

    static string Short(string? name) => name==null ? "Unknown" :
        name.StartsWith("Kingdom of ",StringComparison.Ordinal) ? name[11..] : name;

    internal static string Holder(Settlement s) => s.Ownership switch {
        "Player"=>"You", "Unknown"=>"Unknown", "Unassigned"=>"Unassigned", _=>s.Owner
    };

    void Detail()
    {
        if(focus is int id) {
            var holdings=Current.Locations.Where(s=>s.FactionId==id).ToArray();
            var line=Ink.Grid("*,Auto");
            line.Margin=new Thickness(0,2);
            line.Place(Text($"{Short(holdings.FirstOrDefault()?.Kingdom)}   ·   {Count(holdings.Length,"settlement")}",17,Wine,true));
            line.Place(Link(Text("Clear",17,Blue,true),"Clear kingdom",()=>Highlight(id)),1);
            details.Children.Add(line);
        }
        if(chosen==null || !Current.Index.TryGetValue(chosen,out var s)) {
            details.Children.Add(Text(Current.Locations.Length==0 ? "No settlement information for this save." :
                "Choose a settlement on the map or use Find.",18));
            return;
        }
        var prior=FrameIndex==0 ? null:Path.Sheets[FrameIndex-1].Index.GetValueOrDefault(chosen);
        if(prior?.Kind!=s.Kind) prior=null;
        var row=Ink.Grid("*,Auto");
        var title=Heading(s.Name,28);title.Margin=new Thickness(0);
        row.Place(title);
        var changes=VisibleChanges;
        int i=Array.FindIndex(changes,c=>c.Code==chosen);
        if(changes.Length>1 || changes.Length==1 && i<0) {
            var nav=new StackPanel { Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Spacing=6 };
            void Step(int direction) => Select(Current.Index[changes[(i<0 ? direction<0 ? changes.Length-1:0 :
                (i+direction+changes.Length)%changes.Length)].Code]);
            if(changes.Length>1) nav.Children.Add(Link(Text(" ‹ ",21,Blue,true),"Previous settlement",()=>Step(-1)));
            nav.Children.Add(Link(Text(i<0?"View changes":$"Change {i+1} of {changes.Length}",16,Blue,true),"Inspect change",()=>Step(1)));
            nav.Children.Add(Link(Text(" › ",21,Blue,true),"Next settlement",()=>Step(1)));
            row.Place(nav,1);
        }
        details.Children.Add(row);
        string subtitle=s.Kind+(s.BoundName==null?"":$"   ·   Bound to {s.BoundName}");
        var actions=Ink.Grid("*,Auto");
        actions.Place(Text(subtitle,17,Wine,true,22));
        if(returnToBook!=null)
            actions.Place(Link(Text("Settlement details ›",17,Blue,true),"Settlement details",()=>Leave(s)),1);
        details.Children.Add(actions);
        void Field(string name,string? now,string? old=null) {
            var g=Ink.Grid("105,*");
            g.Place(Caps(name,size:16));
            string value=now==null ? "Unknown" : old!=null && old!=now ? $"{old}  →  {now}" : now;
            if(name=="Holder" && returnToBook!=null && s.Ownership=="Noble")
                g.Place(Link(Text(value+"  ›",17,Blue,true,21),"Holder profile",()=>Leave(s,true)),1);
            else g.Place(Text(value,17,now==null?Blue:Brown,true,21),1);
            details.Children.Add(g);
            details.Children.Add(Rule());
        }
        bool control=prior!=null && s.KingdomChanged(prior);
        bool transfer=prior!=null && s.OwnerChanged(prior);
        Field("Kingdom",control?Short(s.Kingdom):s.Kingdom,control ? Short(prior!.Kingdom) : null);
        Field("Holder",Holder(s),transfer?Holder(prior!):null);
        if(Path.Synthetic && s.Prosperity==null && s.Garrison==null && s.Status==null) {
            details.Children.Add(Text("This example shows changes of rule and ownership only.",17,Blue));
            return;
        }
        static string? Amount(long? n)=>n.HasValue?Digits(n.Value):null;
        static string? Prosperity(Settlement? place)=>place?.Prosperity is long n ? $"{place.Wealth} ({Digits(n)})" : null;
        Field("Prosperity",Prosperity(s),Prosperity(prior));
        Field(s.Kind=="Village" ? "Defenders" : "Garrison",Amount(s.Garrison),Amount(prior?.Garrison));
        if(s.Kind!="Village" || s.Prisoners!=null)
            Field("Prisoners",Amount(s.Prisoners),Amount(prior?.Prisoners));
        Field("Relation",s.Relation==null ? null : Signed(s.Relation),prior?.Relation==null ? null : Signed(prior.Relation));
        Field("Status",s.Status,prior?.Status);
    }

    Control Legend()
    {
        var key=new StackPanel { Spacing=-1 };
        key.Children.Add(DoubleRule());
        foreach(var mode in Enum.GetValues<ChangeDisplay>()) {
            string label=mode switch {
                ChangeDisplay.All=>"All changes", ChangeDisplay.Kingdom=>"Kingdom changes",
                ChangeDisplay.Holder=>"Holder changes", _=>"Hide changes"
            };
            string shortLabel=mode switch {
                ChangeDisplay.Kingdom=>"Kingdom", ChangeDisplay.Holder=>"Holder", _=>label
            };
            if(displayKeys.Children.Count>0)displayKeys.Children.Add(Text("✦",10,Wine));
            var button=Link(Text(shortLabel,17,Blue,true,24),label,()=>DisplayChanges(mode));
            button.Tag=mode;
            ToolTip.SetTip(button,mode==ChangeDisplay.Hidden ? "Hide map rings. All changes remain available." :
                mode==ChangeDisplay.Holder ? "Holder changes, including transfers that also changed kingdoms" : label);
            displayKeys.Children.Add(button);
        }
        key.Children.Add(displayKeys);
        var note=Text(terrain ? "Borders are estimated from nearby settlements." :
            "Terrain unavailable. Borders are estimates.",16,Blue,false,22);
        note.TextAlignment=TextAlignment.Center;
        key.Children.Add(note);
        foreach(var group in new[]{new[]{"Town","Castle","Village"},new[]{"Selected","Kingdom","Holder"}}) {
            var guide=new StackPanel { Orientation=Orientation.Horizontal,Spacing=6,HorizontalAlignment=HorizontalAlignment.Center };
            foreach(var kind in group) {
                guide.Children.Add(new Symbol(kind));
                var text=Text(kind switch {"Kingdom"=>"New kingdom","Holder"=>"Holder",_=>kind},16,Blue,true,22);
                text.Margin=new Thickness(0,0,9,0);
                guide.Children.Add(text);
            }
            key.Children.Add(guide);
        }
        return key;
    }

    sealed class Symbol(string kind) : Control
    {
        protected override Size MeasureOverride(Size availableSize) => new(kind=="Town"?26:21,kind=="Town"?30:23);
        public override void Render(DrawingContext context)
        {
            var centre=new Point(Bounds.Width/2,kind=="Town"?19:Bounds.Height/2);
            if(kind is "Selected" or "Kingdom" or "Holder") Chart.Ring(context,centre,7,kind);
            else Chart.Mark(context,centre,kind,Blue);
        }
    }

    void TimelineStrip()
    {
        Rail.Show(Path,FrameIndex,events);
        position.Text=Path.Last<0?"Campaign history":
            $"{(Path.Synthetic?"Example timeline · Fictional events":"Campaign history")}    ·    Record {FrameIndex+1} of {Path.Sheets.Length}";
        bool any=events.Length>0;
        previousChange.IsVisible=nextChange.IsVisible=filter.IsVisible=any;
        previousChange.IsEnabled=FrameIndex>0;
        nextChange.IsEnabled=any && FrameIndex<events[^1];
        speed.IsEnabled=Path.Last>0;
        Caption(filter,ChangesOnly?"✓ Changes only":"Changes only");
        filter.Background=ChangesOnly?Wine:Brushes.Transparent;
        notice.Text=any || Path.Last<1 ? "" : "No matching changes recorded.";
    }
}
