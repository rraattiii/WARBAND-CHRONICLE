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
    readonly Dictionary<uint,IBrush> inks = new();
    readonly Dictionary<(string,int,IBrush),FormattedText> type = new();
    static readonly IBrush Cream = Brush.Parse("#FFEAC1"), Shadow = Brush.Parse("#85341F12");
    static readonly IBrush Outline = Brush.Parse("#422C1A");
    static readonly IPen Fine = new Pen(Outline,1.25);
    static readonly Typeface Face = new(new FontFamily("avares://WarbandChronicle/Assets#Chronicle Semibold"));
    readonly Action<Settlement> choose;
    readonly Action<string?> hint;
    public Chart(Action<Settlement> choose, Action<string?> hint)
    {
        this.choose = choose;
        this.hint = hint;
        Width = Wide; Height = High; ClipToBounds = true;
        Cursor = new Cursor(StandardCursorType.Hand);
    }

    public void Load(Sheet current, Bitmap map, string? chosen, int? highlight)
    {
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
    public void Reveal(Settlement s)
    {
        if (Zoom > 1 && Relief.Located(s)) pan = Clamp(pan + (new Point(Wide/2,High/2) - Screen(s)));
    }
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        Magnify(Math.Pow(1.25, e.Delta.Y),e.GetPosition(this)); e.Handled = true;
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        start = e.GetPosition(this); startPan = pan; dragged = false;
        e.Pointer.Capture(this);
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (start != null && !dragged && Pick(e.GetPosition(this)) is { } s) choose(s);
        start = null;
        e.Pointer.Capture(null);
    }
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
        var c = Relief.Ink(colour);
        return inks[colour] = new SolidColorBrush(Color.FromRgb(c.Red,c.Green,c.Blue));
    }

    FormattedText Letters(string text, int size, IBrush ink)
    {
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

    public static void Mark(DrawingContext dc, Point p, string kind, IBrush ink)
    {
        using var location = dc.PushTransform(Matrix.CreateTranslation(p.X,p.Y));
        if (kind == "Village") {
            dc.DrawEllipse(Cream,null,default,3.6,3.6);
            dc.DrawEllipse(ink,new Pen(Outline,.9),default,2.7,2.7);
        } else if (kind == "Castle") {
            dc.DrawGeometry(ink,new Pen(Cream,2.8),Keep);
            dc.DrawGeometry(ink,Fine,Keep);
            dc.DrawRectangle(Cream,null,new Rect(-1,1,2,4));
        } else {
            dc.DrawEllipse(Shadow,null,new Point(0,7),13,2.5);
            dc.DrawGeometry(ink,new Pen(Cream,3),Gate);
            dc.DrawGeometry(ink,Fine,Gate);
            dc.DrawRectangle(Cream,Fine,new Rect(-2.5,.5,5,6.5),2,2);
            dc.DrawGeometry(ink,new Pen(Outline,1),Flag);
            dc.DrawLine(Fine,new Point(0,-11),new Point(0,-7));
        }
    }

    public override void Render(DrawingContext dc)
    {
        if (image == null) return;
        dc.DrawImage(image, new Rect(pan.X,pan.Y,Wide*Zoom,High*Zoom));
        if (Zoom == 1 && sheet.Locations.All(s => !Relief.Located(s) || ((Vector)(Screen(s)-new Point(81,83))).Length>70)) Compass(dc);
        var visible = sheet.Locations.Where(Relief.Located).Where(s => new Rect(0,0,Wide,High).Contains(Screen(s)))
            .OrderBy(s => s.Kind == "Town" ? 2 : s.Kind == "Castle" ? 1 : 0).ToArray();
        var avoid = new List<Rect>();
        foreach (var s in visible) {
            var p = Screen(s);
            bool chosen = selected == s.Code, hot = s.Code == hover;
            bool change = sheet.Changes.Any(t => t.Code == s.Code);
            using var alpha = dc.PushOpacity(focus != null && s.FactionId != focus && !hot ? .26 : 1);
            if (change || hot || chosen) {
                double radius = s.Kind == "Town" ? 18 : s.Kind == "Castle" ? 11 : 7;
                dc.DrawEllipse(Brush.Parse("#75FFF1BC"),new Pen(Cream,3),p,radius,radius);
                dc.DrawEllipse(null,new Pen(change ? Wine : Blue,1.8),p,radius,radius);
                if (chosen) dc.DrawEllipse(null,new Pen(Blue,1.4),p,radius+3,radius+3);
            }
            Mark(dc,p,s.Kind,Pigment(sheet.Kingdoms.FirstOrDefault(k=>k.Id==s.FactionId)?.Colour ?? 0xff98785d));
            double r = s.Kind == "Town" ? 11 : s.Kind == "Castle" ? 6 : 3;
            avoid.Add(new Rect(p.X-r,p.Y-r,2*r,2*r));
        }

        var used = new List<Rect>();
        foreach (var s in visible.Reverse().Where(s => s.Code==hover || s.Code==selected || s.Kind=="Town" ||
            Zoom>=2 && (s.Kind=="Castle" || Zoom>=3.4)).OrderByDescending(s => s.Code==hover).ThenByDescending(s=>s.Code==selected)) {
            var p = Screen(s);
            bool main = s.Code==hover || s.Code==selected;
            var size = main ? 19 : s.Kind=="Town" ? 17 : 15;
            var label = Letters(s.Name,size,main ? Wine : Outline);
            var glow = Letters(s.Name,size,Cream);
            var w = label.Width;
            double h = size+1, gap = main ? 21 : 13;
            var candidates = new[] {new Point(p.X-w/2,p.Y+gap-2), new Point(p.X+gap,p.Y-h/2),
                new Point(p.X-w-gap,p.Y-h/2),new Point(p.X-w/2,p.Y-gap-h-6),
                new Point(p.X-w-7,p.Y+gap-3),new Point(p.X+6,p.Y+gap-3)};
            var boxes = candidates.Select(q=>new Rect(q.X,q.Y,w,h))
                .Where(r=>r.Left>3 && r.Right<Wide-3 && r.Top>3 && r.Bottom<High-3 && !used.Any(u=>u.Intersects(r)))
                .OrderBy(r=>avoid.Count(a=>a.Intersects(r))).ToArray();
            if (boxes.Length==0) continue;
            var box=boxes[0];
            used.Add(box.Inflate(1));
            var origin = box.Position - new Vector(0,(label.Height-h)/2);
            using var alpha = dc.PushOpacity(focus != null && s.FactionId != focus && !main ? .4 : 1);
            for(int i=0;i<8;i++) dc.DrawText(glow,origin+new Vector(Math.Cos(i*Math.PI/4)*1.4,Math.Sin(i*Math.PI/4)*1.4));
            dc.DrawText(label,origin);
        }
        dc.DrawRectangle(null, Fine, new Rect(1,1,Wide-2,High-2));
    }
}
