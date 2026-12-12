using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using static WarbandChronicle.Ink;

namespace WarbandChronicle;

sealed class Chart : Control
{
    public const double Wide = 856, High = Wide * Relief.Height / Relief.Width;
    public double Zoom { get; private set; } = 1;
    Vector pan;
    Point? start;
    Vector startPan;
    bool dragged;
    Sheet sheet = null!;
    Bitmap? image;
    string? selected, hover;
    int? focus;
    ChangeDisplay display;
    readonly Dictionary<string,string> changes=new();
    static readonly Pen SmallHolder=new(Wine,1.5,new DashStyle([1.6,1.8],0));
    static readonly Pen SmallKingdom=new(Wine,1.7);
    readonly Dictionary<uint,IBrush> inks = new();
    readonly Dictionary<(string,int,IBrush),FormattedText> type = new();
    static readonly IBrush Cream = Brush.Parse("#FFEAC1"), Shadow = Brush.Parse("#85341F12");
    static readonly IBrush Outline = Brush.Parse("#422C1A");
    static readonly IPen Fine = new Pen(Outline,1.25);
    static readonly Typeface Face = new(new FontFamily("avares://WarbandChronicle/Assets#Chronicle Semibold"));
    readonly Action<Settlement> choose;
    readonly Action<string?> hint;
    readonly Action interrupt;
    public Chart(Action<Settlement> choose, Action<string?> hint, Action interrupt)
    {
        this.interrupt = interrupt;
        this.choose = choose;
        this.hint = hint;
        Width = Wide; Height = High; ClipToBounds = true;
        Cursor = new Cursor(StandardCursorType.Hand);
    }

    public void Load(Sheet current, Bitmap map, string? chosen, int? highlight, ChangeDisplay mode)
    {
        if(sheet!=current || display!=mode) {
            display=mode;
            changes.Clear();
            foreach(var c in current.Changes) {
                if(mode==ChangeDisplay.Hidden) break;
                if(mode!=ChangeDisplay.Holder && c.Kingdom!=null) changes[c.Code]="Kingdom";
                else if(mode!=ChangeDisplay.Kingdom && c.Holder!=null) changes[c.Code]="Holder";
            }
        }
        sheet = current;
        image = map;
        selected = chosen;
        focus = highlight;
        hover = null;
        hint(null);
        InvalidateVisual();
    }

    public Point Screen(Settlement s) => Relief.PointOf(s) * (Wide * Zoom / Relief.Width) + pan;
    public Settlement? Pick(Point at)
    {
        Settlement? nearest = null;
        double best = double.PositiveInfinity;
        foreach (var s in sheet.Locations) {
            if (!Relief.Located(s)) continue;
            var distance = ((Vector)(Screen(s)-at)).Length;
            if (distance >= best || distance >= (s.Kind == "Town" ? 15 : 10)) continue;
            nearest = s;
            best = distance;
        }
        return nearest;
    }

    Vector Clamp(Vector offset) => new(Math.Clamp(offset.X, Wide*(1-Zoom), 0), Math.Clamp(offset.Y, High*(1-Zoom), 0));
    public void Magnify(double factor, Point? anchor = null)
    {
        var target = anchor ?? new Point(Wide/2,High/2);
        var before = Zoom;
        Zoom = Math.Clamp(Zoom*factor, 1, 5);
        pan = Clamp((Vector)target - ((Vector)target-pan)*(Zoom/before));
        InvalidateVisual();
    }
    public bool Visible(Settlement s) => Relief.Located(s) && new Rect(0,0,Wide,High).Contains(Screen(s));
    public void Reveal(Settlement s)
    {
        if (Zoom > 1 && Relief.Located(s) && !Visible(s)) pan = Clamp(pan + (new Point(Wide/2,High/2) - Screen(s)));
    }
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        interrupt();
        Magnify(Math.Pow(1.25, e.Delta.Y),e.GetPosition(this)); e.Handled = true;
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        interrupt();
        start = e.GetPosition(this); startPan = pan; dragged = false;
        e.Pointer.Capture(this);
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        var p=e.GetPosition(this);
        if (start is Point down && Clicked(down,p,dragged) && Pick(p) is { } s) choose(s);
        start = null;
        e.Pointer.Capture(null);
    }
    internal static bool Clicked(Point down,Point up,bool dragged) => !dragged && ((Vector)(up-down)).Length<=4;
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) => start = null;
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        var p = e.GetPosition(this);
        if (start is Point down && (dragged || ((Vector)(p-down)).Length > 4)) {
            dragged = true;
            pan = Clamp(startPan+(p-down));
            hover = null;
            hint(null);
            InvalidateVisual();
            return;
        }
        var hit = Pick(p);
        if (hit?.Code == hover) return;
        hover = hit?.Code;
        hint(hit == null ? null : $"{hit.Name}   ·   {hit.Kingdom ?? "Unknown"}   ·   {hit.Owner}");
        InvalidateVisual();
    }
    protected override void OnPointerExited(PointerEventArgs e)
    {
        hover = null;
        hint(null);
        InvalidateVisual();
    }

    public IBrush Pigment(uint colour)
    {
        if (inks.TryGetValue(colour, out var saved)) return saved;
        if (inks.Count>=128) inks.Clear();
        var c = Relief.Ink(colour);
        return inks[colour] = new SolidColorBrush(Color.FromRgb(c.Red,c.Green,c.Blue));
    }

    FormattedText Letters(string text, int size, IBrush ink)
    {
        if (type.Count>=1024) type.Clear();
        var key = (text,size,ink);
        if (!type.TryGetValue(key,out var letters))
            type[key] = letters = new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,Face,size,ink);
        return letters;
    }

    void Compass(DrawingContext dc)
    {
        var centre = new Point(81,83);
        Point At(double radius, double angle) => centre + new Vector(radius*Math.Sin(angle),-radius*Math.Cos(angle));
        var fine = new Pen(Brush.Parse("#98633F20"),.9);
        dc.DrawEllipse(Brush.Parse("#40EEDCAB"),fine,centre,39,39);
        foreach (int r in new[] { 26,32,36 }) dc.DrawEllipse(null,fine,centre,r,r);
        for (int i = 0; i < 48; i++) dc.DrawLine(fine,At(36,i*Math.PI/24),At(i%3==0 ? 31 : 34,i*Math.PI/24));
        for (int i=0;i<16;i++) {
            double a=i*Math.PI/8;
            var tip=At(i%4==0 ? 45 : i%2==0 ? 30 : 20,a);
            for (int j=-1;j<=1;j+=2) {
                var part=new StreamGeometry();
                using (var g=part.Open()) {
                    g.BeginFigure(centre,true);g.LineTo(At(i%4==0 ? 9 : 6,a+j*.4));g.LineTo(tip);g.EndFigure(true);
                }
                dc.DrawGeometry(j==1 ? Cream : i%4==0 ? Wine : Outline,fine,part);
            }
        }
        dc.DrawEllipse(Gold,Fine,centre,5,5);
        dc.DrawEllipse(Wine,null,centre,2.5,2.5);
        foreach (var (label,x,y) in new[] { ("N",81,24), ("S",81,137), ("W",24,81), ("E",137,81) }) {
            var glyph = Letters(label,14,Outline);
            dc.DrawText(glyph,new Point(x-glyph.Width/2,y-glyph.Height/2));
        }
    }

    static readonly Geometry Keep = Geometry.Parse("M-6 -6h3v3h2v-3h2v3h2v-3h3v5l-1 1v5H-5V0l-1 -1Z");
    static readonly Geometry Gate = Geometry.Parse("M-10 7V-6h2v2h2v-2h2v4h1v-7h2v2h2v-2h2v7h1v-4h2v2h2v-2h2V7Z");
    static readonly Geometry Flag = Geometry.Parse("M0 -10V-18L11 -15L0 -12Z");

    static readonly Pen DotPen=new(Outline,.9), CastlePen=new(Cream,2.8),
        GatePen=new(Cream,3), FlagPen=new(Outline,1);
    static readonly IBrush Neutral = Brush.Parse("#98785d");

    public static void Mark(DrawingContext dc, Point p, string kind, IBrush ink)
    {
        using var location = dc.PushTransform(Matrix.CreateTranslation(p.X,p.Y));
        if (kind == "Village") {
            dc.DrawEllipse(Cream,null,default,3.6,3.6);
            dc.DrawEllipse(ink,DotPen,default,2.7,2.7);
        } else if (kind == "Castle") {
            dc.DrawGeometry(ink,CastlePen,Keep);
            dc.DrawGeometry(ink,Fine,Keep);
            dc.DrawRectangle(Cream,null,new Rect(-1,1,2,4));
        } else {
            dc.DrawEllipse(Shadow,null,new Point(0,7),13,2.5);
            dc.DrawGeometry(ink,GatePen,Gate);
            dc.DrawGeometry(ink,Fine,Gate);
            dc.DrawRectangle(Cream,Fine,new Rect(-2.5,.5,5,6.5),2,2);
            dc.DrawGeometry(ink,FlagPen,Flag);
            dc.DrawLine(Fine,new Point(0,-11),new Point(0,-7));
        }
    }

    static readonly Pen ControlRing = new(Wine,2.2);
    static readonly Pen HolderRing = new(Wine,2.3,new DashStyle([2.5,1.6],0));
    static readonly Pen ChoiceRing = new(Blue,1.9);
    static readonly Pen Edge = new(Cream,3.8);
    static readonly IBrush Tint=Brush.Parse("#65FFF1BC");
    public static void Ring(DrawingContext dc, Point p, double radius, string key)
    {
        dc.DrawEllipse(Tint,Edge,p,radius,radius);
        dc.DrawEllipse(null,key=="Holder" ? HolderRing : key=="Kingdom" ? ControlRing : ChoiceRing,p,radius,radius);
        if(key=="Selected") {
            dc.DrawEllipse(null,new Pen(Blue,1),p,radius+2.5,radius+2.5);
            dc.DrawEllipse(Blue,Fine,p-new Vector(0,radius+1),2,2);
        }
    }

    static readonly Vector[] Halo=[new(1.4,0),new(-1.4,0),new(0,1.4),new(0,-1.4)];
    internal readonly Dictionary<string,Rect> Labels = new();
    public override void Render(DrawingContext dc)
    {
        if (image == null) return;
        dc.DrawImage(image,new Rect(pan.X,pan.Y,Wide*Zoom,High*Zoom));
        var visible=sheet.Locations.Where(Visible).OrderBy(s=>s.Code,StringComparer.Ordinal).ToArray();
        bool dense=changes.Count>32*Zoom*Zoom;
        var colours=sheet.Kingdoms.ToDictionary(k=>k.Id,k=>Pigment(k.Colour));
        var avoid=new List<Rect>();
        var villageDots=new List<Rect>();
        if(Zoom==1 && visible.All(s=>((Vector)(Screen(s)-new Point(81,83))).Length>70)) {
            Compass(dc);
            avoid.Add(new Rect(15,15,132,132));
        }
        foreach (var s in visible.OrderBy(s=>s.Code==selected ? 3 : s.Kind=="Town" ? 2 : s.Kind=="Castle" ? 1 : 0)) {
            var p=Screen(s);
            bool chosen=selected==s.Code, hot=hover==s.Code;
            var change=changes.GetValueOrDefault(s.Code);
            using var alpha=focus!=null && s.FactionId!=focus && !hot && !chosen ? dc.PushOpacity(.49) : default;
            double radius=s.Kind=="Town" ? 18 : s.Kind=="Castle" ? 11 : 7;
            if(chosen) Ring(dc,p,radius+(change==null ? 0 : 4),"Selected");
            else if(hot) dc.DrawEllipse(Tint,ChoiceRing,p,radius+2,radius+2);
            else if(focus!=null && s.FactionId==focus) dc.DrawEllipse(Cream,Fine,p,radius-1,radius-1);
            // Keep the changed sites discoverable without 180 competing halos.
            if(change!=null && (!dense || chosen || hot || s.Kind=="Town" && change=="Kingdom"))
                Ring(dc,p,radius,change);
            else if(change!=null && (s.Kind!="Village" || change=="Kingdom")) {
                double r0=s.Kind=="Town" ? 14 : s.Kind=="Castle" ? 9 : 4.6;
                dc.DrawEllipse(null,change=="Kingdom"?SmallKingdom:SmallHolder,p,r0,r0);
            }
            Mark(dc,p,s.Kind,colours.GetValueOrDefault(s.FactionId ?? -1,Neutral));
            if(dense && s.Kind=="Village" && change=="Holder" && !chosen && !hot)
                dc.DrawEllipse(Wine,null,p-new Vector(0,4.5),1.25,1.25);
            double r=chosen ? radius+6 : change!=null ? radius+2 : s.Kind=="Town" ? 13 : s.Kind=="Castle" ? 8 : 4;
            double top=s.Kind=="Town" ? Math.Max(19,r) : r;
            var block=new Rect(p.X-r,p.Y-top,2*r,top+r);
            if(s.Kind=="Village" && !chosen && !hot)villageDots.Add(block);
            else avoid.Add(block);
        }

        Labels.Clear();
        int Rank(Settlement s) {
            if(s.Code==selected)return 0;
            if(s.Code==hover)return 1;
            int kind=s.Kind=="Town" ? 2 : s.Kind=="Castle" ? 5 : 8;
            return kind+(changes.GetValueOrDefault(s.Code) switch {"Kingdom"=>0,"Holder"=>1,_=>2});
        }
        bool Label(Settlement s) {
            if(s.Code==selected || s.Code==hover || s.Kind=="Town")return true;
            bool political=changes.GetValueOrDefault(s.Code)=="Kingdom";
            if(s.Kind=="Castle")return Zoom>=(political?1.25:1.65);
            return Zoom>=(political?2.15:changes.ContainsKey(s.Code)?2.55:3);
        }
        foreach(var s in visible.Where(Label).OrderBy(Rank)) {
            var p=Screen(s);
            bool main=s.Code==selected || s.Code==hover;
            int size=main ? 19 : s.Kind=="Town" ? 17 : 15;
            var label=Letters(s.Name,size,main ? Wine : Outline);
            var glow=Letters(s.Name,size,Cream);
            double w=label.Width,h=Math.Max(label.Height,size+2);
            double gap=(s.Kind=="Town"?15:s.Kind=="Castle"?10:6)+(main ? 11 : changes.ContainsKey(s.Code)?6:0);
            double above=p.Y-gap-h-(s.Kind=="Town"?6:0);
            Point[] candidates=[new(p.X-w/2,p.Y+gap),new(p.X+gap,p.Y-h/2),new(p.X-w-gap,p.Y-h/2),
                new(p.X-w/2,above),new(p.X-w-7,p.Y+gap),new(p.X+6,p.Y+gap),new(p.X-w-7,above),new(p.X+6,above)];
            Rect? found=null;
            int fewest=int.MaxValue;
            foreach(var q in candidates) {
                var r=new Rect(q.X,q.Y,w,h).Inflate(1.5);
                if(r.Left<4 || r.Right>Wide-4 || r.Top<4 || r.Bottom>High-4 ||
                    Labels.Values.Any(u=>u.Intersects(r)) || avoid.Any(a=>a.Intersects(r))) continue;
                int dots=villageDots.Count(dot=>dot.Intersects(r));
                if(dots>=fewest || dots>0 && !main && s.Kind!="Town")continue;
                found=r;fewest=dots;
                if(dots==0) break;
            }
            if(found==null && (selected==s.Code || s.Kind=="Town")) {
                // Search a small neighbourhood before dropping a town label.
                double left=Math.Clamp(p.X-w/2,6,Math.Max(6,Wide-w-6));
                for(int d=0;d<=15 && found==null;d+=5) foreach(int sign in new[]{1,-1}) foreach(int dx in new[]{-16,16,-30,30,0}) {
                    double top=sign>0?p.Y+gap+d:above-d;
                    var r=new Rect(left+dx,top,w,h).Inflate(1.5);
                    if(found!=null || r.Left<4 || r.Right>Wide-4 || r.Top<4 || r.Bottom>High-4 ||
                        avoid.Any(a=>a.Intersects(r)) || Labels.Values.Any(a=>a.Intersects(r)))continue;
                    found=r;break;
                }
                if(selected==s.Code)found??=new Rect(left,Math.Clamp(p.Y+gap,6,High-h-6),w,h);
            }
            if(found is not Rect box) continue;
            Labels[s.Code]=box;
            var origin=box.Center-new Vector(w/2,label.Height/2);
            using var alpha=dc.PushOpacity(focus!=null && s.FactionId!=focus && !main ? .65 : 1);
            foreach(var v in Halo)dc.DrawText(glow,origin+v);
            dc.DrawText(label,origin);
        }
        dc.DrawRectangle(null,Fine,new Rect(1,1,Wide-2,High-2));
    }
}
