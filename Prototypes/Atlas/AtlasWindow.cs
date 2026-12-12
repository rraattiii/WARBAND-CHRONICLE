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

sealed partial class AtlasWindow : Window
{
    internal const double PageWidth = 1360, PageHeight = 800;
    readonly Preview data;
    readonly Relief map;
    readonly bool terrain;
    readonly StackPanel ledger = new(), step = new();
    readonly TextBlock hint = Text("",17,Gold,true);
    readonly Grid sheet = Ink.Grid("856,*");
    readonly Grid stage = Ink.Grid(rows:"54,668,78");
    readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromSeconds(3) };
    readonly Button play, earlier, later;
    internal readonly Chart Chart;
    internal Timeline Path { get; private set; }
    internal int FrameIndex { get; private set; }
    internal bool Playing => clock.IsEnabled;
    internal Sheet Current => Path.Sheets[FrameIndex];
    string? chosen;
    int? focus;
    string? fact;
    static readonly IBrush Leather = Brush.Parse("#502415");
    static readonly IBrush Trim = Brush.Parse("#B9955F");

    public AtlasWindow(Preview data, Relief map)
    {
        this.data = data;
        this.map = map;
        terrain = map.HasTerrain;
        Title = "Warband Chronicle · Atlas of Calradia · Isolated preview";
        Width = PageWidth; Height = PageHeight;
        MinWidth = 930; MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Opened += (_,_) => {
            if (Screens.ScreenFromWindow(this) is { } s) {
                Width = Math.Min(Width,s.WorkingArea.Width/s.Scaling-18);
                Height = Math.Min(Height,s.WorkingArea.Height/s.Scaling-48);
            }
        };
        var background = new ImageBrush(BookArt.Wood) { Stretch = Stretch.Fill };
        Background = background;
        stage.Width = PageWidth;stage.Height = PageHeight;
        Content = new Grid {
            Background=background,
            Children={new Viewbox { Child=stage,Stretch=Stretch.Uniform, HorizontalAlignment=HorizontalAlignment.Center,
                VerticalAlignment=VerticalAlignment.Center }}
        };
        stage.Place(HeadingBar());
        Path = data.Demo;
        Chart = new Chart(Select, v=>hint.Text = v ?? fact);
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
        page.Place(Scroll(ledger));
        page.Place(Legend(),row:1);
        sheet.Place(page,1);
        sheet.Place(FindPanel());
        var cover = Ink.Grid();
        cover.Margin = new Thickness(15,0);
        cover.Place(new Border { Background=Leather, BorderBrush=Trim, BorderThickness=new Thickness(2), Padding=new Thickness(14),
            BoxShadow=BoxShadows.Parse("0 3 8 0 #130802, inset 0 0 8 4 #200D06"),CornerRadius=new CornerRadius(7),
            Child=new Border { BorderBrush=Trim,BorderThickness=new Thickness(1),Child=sheet } });
        foreach (var x in new[]{1,-1}) foreach (var y in new[]{1,-1})
            cover.Place(new Image { Source=BookArt.Corner, Width=65,Height=65,
                HorizontalAlignment=x==1 ? HorizontalAlignment.Left : HorizontalAlignment.Right,
                VerticalAlignment=y==1 ? VerticalAlignment.Top : VerticalAlignment.Bottom,
                RenderTransform=new ScaleTransform(x,y), IsHitTestVisible=false });
        stage.Place(cover,row:1);

        var foot = Ink.Grid("142,132,*,132");
        foot.Margin=new Thickness(30,4,30,5);
        play=KeyButton("Play",Toggle);play.Classes.Add("selected");
        earlier=KeyButton("‹ Earlier",()=>Go(FrameIndex-1));
        later=KeyButton("Later ›",()=>Go(FrameIndex+1));
        foot.Place(play);foot.Place(earlier,1);
        step.VerticalAlignment=VerticalAlignment.Center;
        step.HorizontalAlignment=HorizontalAlignment.Stretch;
        foot.Place(step,2);foot.Place(later,3);
        stage.Place(foot,row:2);
        clock.Tick+=(_,_)=>Advance();
        Closed+=(_,_)=>clock.Stop();
        AddHandler(KeyDownEvent,(_,e)=>{
            if(finder.IsVisible) { FindKey(e);return; }
            if(e.Key==Key.F && e.KeyModifiers.HasFlag(KeyModifiers.Control)) { Find();e.Handled=true;return; }
            switch(e.Key) {
                case Key.Space: Toggle(); break;
                case Key.Left: Go(FrameIndex-1); break;
                case Key.Right: Go(FrameIndex+1); break;
                case Key.Home: Go(0); break;
                case Key.End: Go(Path.Sheets.Length-1); break;
                case Key.Add: case Key.OemPlus: Chart.Magnify(1.25); break;
                case Key.Subtract: case Key.OemMinus: Chart.Magnify(.8); break;
                case Key.Escape: Stop(); focus=null; chosen=null; Paint(); break;
                default: return;
            }
            e.Handled = true;
        },Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Switch(true);
    }

    static Button KeyButton(string label, Action action)
    {
        var b = MetalKey(label,action,20);
        b.Width=128;b.Height=44;
        b.VerticalAlignment=VerticalAlignment.Center;
        return b;
    }

    Control HeadingBar()
    {
        var header = Ink.Grid("Auto,*,Auto");
        header.Margin=new Thickness(28,0);
        var title = new StackPanel { Orientation=Orientation.Horizontal, Spacing=11, VerticalAlignment=VerticalAlignment.Center,
            Effect=new DropShadowEffect { OffsetX=1,OffsetY=2,BlurRadius=3 } };
        var crest=BookArt.Crest();crest.Width=29;crest.Height=38;
        title.Children.Add(crest);
        title.Children.Add(Caps("Warband Chronicle",Gold,25,1.6));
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
        Tool("Find","Find settlement",Find);
        Tool("−","Zoom out",()=>Chart.Magnify(.75));
        Tool("Reset view","Reset view",()=>{focus=null;Chart.Magnify(0);Paint();});
        Tool("+","Zoom in",()=>Chart.Magnify(1.4));
        header.Place(zoom,2);
        return header;
    }

    internal void Switch(bool synthetic)
    {
        CloseFind();
        Path = synthetic ? data.Demo : data.Real;
        focus=null;chosen=null;Chart.Magnify(0);
        Go(synthetic ? 1 : 0);
    }
    void Stop()
    {
        clock.Stop();
        ((TextBlock)play.Content!).Text=FrameIndex==Path.Sheets.Length-1 ? "Replay" : "Play";
    }
    internal void Toggle()
    {
        if (Playing) { Stop();return; }
        if (FrameIndex==Path.Sheets.Length-1) Go(0);
        if (Path.Sheets.Length<2) return;
        ((TextBlock)play.Content!).Text="Pause";
        clock.Start();
    }
    internal void Advance()
    {
        if (!Playing) return;
        Go(FrameIndex+1,true);
    }
    internal void Go(int n,bool autoplay=false)
    {
        FrameIndex=Math.Clamp(n,0,Path.Sheets.Length-1);
        if (!autoplay || FrameIndex==Path.Sheets.Length-1) Stop();
        focus = null;
        var biggest=Current.Changes.OrderByDescending(c=>c.Kind=="Town").ThenByDescending(c=>c.Kind=="Castle").FirstOrDefault();
        if (biggest!=null) chosen=biggest.Code;
        if (chosen==null || !Current.Index.ContainsKey(chosen))
            chosen = Current.Locations.Where(s=>s.Kind=="Town" && Relief.Located(s)).MinBy(s=>s.X*s.X+s.Y*s.Y)?.Code;
        if (chosen!=null && biggest!=null) Chart.Reveal(Current.Index[chosen]);
        Paint();
    }

    void Paint()
    {
        earlier.IsEnabled=FrameIndex>0;
        later.IsEnabled=FrameIndex<Path.Sheets.Length-1;
        play.IsEnabled=Path.Sheets.Length>1;
        int changed=Current.Changes.Count(c=>c.Kingdom!=null);
        int holders=Current.Changes.Count(c=>c.Holder!=null);
        fact = FrameIndex==0 ? "Opening record" : changed+holders==0 ? "No change of rule or ownership" :
            changed==0 ? $"{Count(holders,"change")} of holder    ·    Same kingdom" :
            $"{Count(changed,"settlement")} under new rule    ·    {Count(holders,"change")} of holder";
        Chart.Load(Current,map.Draw(Current,focus),chosen,focus);
        ledger.Children.Clear();
        var tabs = Sections(["Synthetic demo","Campaign saves"],Path.Synthetic?0:1,i=>Switch(i==0));
        tabs.HorizontalAlignment=HorizontalAlignment.Center;
        ledger.Children.Add(tabs);
        var title = Ink.Grid("*,Auto");
        title.Margin=new Thickness(0,2,0,2);
        var date=Heading(Date(Current.Info.CampaignDate),29);
        date.Margin=new Thickness(0);
        title.Place(date);
        title.Place(Text(Current.Info.CampaignTime,21,Blue,true),1);
        ledger.Children.Add(title);
        ledger.Children.Add(DoubleRule());
        Kingdoms();
        Detail();
        TimelineStrip();
    }

    void Kingdoms()
    {
        const string widths = "48*,17*,18*,17*";
        var header = Ink.Grid(widths);
        header.Margin=new Thickness(0,3,0,2);
        string[] names=["Kingdom","Towns","Castles","Villages"];
        for(int j=0;j<4;j++) {
            var t=Caps(names[j],size:16);
            if (j>0) t.TextAlignment=TextAlignment.Center;
            header.Place(t,j);
        }
        ledger.Children.Add(header);
        ledger.Children.Add(Rule());
        foreach(var k in Current.Kingdoms.Where(k=>k.Listed && Current.Locations.Any(s=>s.FactionId==k.Id))) {
            var row=Ink.Grid(widths);
            row.Margin=new Thickness(0,1);
            var name=Ink.Grid("26,*");
            name.Place(new Avalonia.Controls.Shapes.Path {
                Data=Geometry.Parse("M1 1H18V11Q18 17 9.5 22Q1 17 1 11Z"),
                Stroke=Brown,StrokeThickness=1.35,Fill=Chart.Pigment(k.Colour),Width=21,Height=24,
                HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center });
            var label = k.Name.StartsWith("Kingdom of ",StringComparison.Ordinal) ? k.Name[11..] : k.Name;
            name.Place(Text(label,17,focus==k.Id?Wine:Blue,true,23),1);
            row.Place(name);
            int column=0;
            foreach (var kind in new[]{"Town","Castle","Village"}) {
                int Total(Sheet page) => page.Locations.Count(s=>s.FactionId==k.Id && s.Kind==kind);
                int count=Total(Current);
                int diff=FrameIndex==0 ? 0 : count-Total(Path.Sheets[FrameIndex-1]);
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
            if(focus==k.Id)b.Background=Brush.Parse("#26973C12");
            ToolTip.SetTip(b,"Highlight "+k.Name);
            ledger.Children.Add(b);
            ledger.Children.Add(Rule());
        }
        var divider=Flourish();
        divider.Margin=new Thickness(0,3,0,0);
        ledger.Children.Add(divider);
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
            line.Place(Text($"{Short(holdings.FirstOrDefault()?.Kingdom)}   ·   {Count(holdings.Length,"settlement")}",17,Wine,true));
            line.Place(Link(Text("Clear",17,Blue,true),"Clear kingdom",()=>Highlight(id)),1);
            ledger.Children.Add(line);
        }
        if(chosen==null || !Current.Index.TryGetValue(chosen,out var s)) {
            ledger.Children.Add(Text(Current.Locations.Length==0 ? "No settlement information for this save." :
                "Choose a settlement on the map or use Find.",18));
            return;
        }
        var prior=FrameIndex==0 ? null:Path.Sheets[FrameIndex-1].Index.GetValueOrDefault(chosen);
        if(prior?.Kind!=s.Kind) prior=null;
        var row=Ink.Grid("*,Auto");
        var title=Heading(s.Name,28);title.Margin=new Thickness(0);
        row.Place(title);
        var changes=Current.Changes.OrderByDescending(c=>c.Kind=="Town").ThenByDescending(c=>c.Kind=="Castle").ToArray();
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
        ledger.Children.Add(row);
        string subtitle=s.Kind+(s.BoundName==null?"":$"   ·   Bound to {s.BoundName}");
        ledger.Children.Add(Text(subtitle,17,Wine,true,22));
        void Field(string name,string? now,string? old=null) {
            var g=Ink.Grid("110,*");
            g.Place(Caps(name,size:16));
            string value=now==null ? "Unknown" : old!=null && old!=now ? $"{old}  →  {now}" : now;
            g.Place(Text(value,17,now==null?Blue:Brown,true,23),1);
            ledger.Children.Add(g);
            ledger.Children.Add(Rule());
        }
        bool control=prior!=null && s.KingdomChanged(prior);
        bool transfer=prior!=null && s.OwnerChanged(prior);
        Field("Kingdom",control?Short(s.Kingdom):s.Kingdom,control ? Short(prior!.Kingdom) : null);
        Field("Holder",Holder(s),transfer?Holder(prior!):null);
        if(Path.Synthetic && s.Prosperity==null && s.Garrison==null && s.Status==null) {
            ledger.Children.Add(Text("This example shows changes of rule and ownership only.",17,Blue));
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
        var key=new StackPanel();
        key.Children.Add(DoubleRule());
        var note=Text(terrain ? "Borders are estimated from nearby settlements." :
            "Terrain unavailable. Borders are estimates.",16,Blue,false,22);
        note.TextAlignment=TextAlignment.Center;
        key.Children.Add(note);
        foreach(var group in new[]{new[]{"Town","Castle","Village"},new[]{"Selected","Kingdom","Holder"}}) {
            var guide=new StackPanel { Orientation=Orientation.Horizontal,Spacing=6,HorizontalAlignment=HorizontalAlignment.Center };
            foreach(var kind in group) {
                guide.Children.Add(new Symbol(kind));
                var text=Text(kind switch {"Kingdom"=>"New kingdom","Holder"=>"Holder only",_=>kind},16,Blue,true,22);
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
        step.Children.Clear();
        var info=Caps(Path.Synthetic ? "Synthetic history" : "Recorded campaign",Gold,17,1);
        info.HorizontalAlignment=HorizontalAlignment.Center;
        step.Children.Add(info);
        var times = Ink.Grid(string.Join(",",Path.Sheets.Select(_=>"*")));
        times.Margin=new Thickness(14,0);
        for(int i=0;i<Path.Sheets.Length;i++) {
            int at=i;
            var t=Path.Sheets[i];
            var box=Ink.Grid(rows:"15,23");
            var bar=new Border { Height=2,Background=at<=FrameIndex?Gold:Trim };
            box.Place(bar);
            box.Place(new Border { Width=at==FrameIndex?13:8,Height=at==FrameIndex?13:8,
                RenderTransform=new RotateTransform(45),BorderThickness=new Thickness(1.5),
                BorderBrush=Gold,Background=at==FrameIndex?Wine:at<FrameIndex?Gold:Leather,
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center });
            var stamp=Text(Path.Synthetic?Date(t.Info.CampaignDate).Split(',')[0]:t.Info.CampaignTime,
                17,at==FrameIndex?Brush.Parse("#FFF6CE"):Gold,at==FrameIndex);
            stamp.TextAlignment=TextAlignment.Center;box.Place(stamp,row:1);
            var b=Link(box,$"Record {i+1}",()=>Go(at));
            b.HorizontalAlignment=b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            times.Place(b,i);
        }
        step.Children.Add(times);
    }
}
