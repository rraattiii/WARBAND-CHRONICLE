using System.Text;
using System.Net;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using static WarbandChronicle.JournalText;
using static WarbandChronicle.Ink;

namespace WarbandChronicle;

record BookOptions(bool Full = true, bool Notes = false, bool Statistics = true, bool Detail = false, bool Map = false);

static class CampaignBook
{
    public static string Compose(Records book, BookOptions options, bool html, Sheet? map, CancellationToken stop)
    {
        var pages = new StringBuilder();
        var path = book.Path;
        var first = path[0].Info;
        var last = path[^1].Info;
        string DateOf(SnapshotInfo i) => $"{Entry.Date(i)} · {i.CampaignTime}";
        void Add(string tag,string text) {
            if (pages.Length > 16_000_000) throw new IOException("Choose a shorter range.");
            if (html) pages.Append('<').Append(tag).Append('>').Append(WebUtility.HtmlEncode(text)).Append("</").Append(tag).AppendLine(">");
            else pages.AppendLine(text).AppendLine();
        }
        if(html)pages.Append("""
            <!DOCTYPE html><html lang="en"><head><meta charset="utf-8">
            <meta name="viewport" content="width=device-width,initial-scale=1">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'">
            <title>Warband Chronicle · Campaign book</title>
            <style>
            body{background:#372218;color:#321e0e;margin:auto;max-width:52rem;font:1.16rem/1.55 Georgia,'Times New Roman',serif}
            main{padding:7%;background:#fcf4df;overflow-wrap:anywhere;border:6px double #a8834c}
            h1,h2,h3,small{color:#782819;line-height:1.2;break-after:avoid}
            header{text-align:center;padding:8% 0;border-bottom:4px double #977440}
            h1{font-size:2.5em;margin:.3em auto}h2{border-bottom:1px solid #aa8250;margin:2em 0 .6em;padding-bottom:.2em}
            h3{margin:1.5em auto .2em}p{margin:.4em 0}small{letter-spacing:.12em}
            blockquote{white-space:pre-wrap;border-left:3px solid #a8834c;margin:1em 0;padding:0 1em}
            article,svg{break-inside:avoid}article{border-bottom:1px solid #c7ad86;padding-bottom:.7em}
            @page{margin:20mm 18mm;@bottom-center{content:counter(page)}}
            @media print{body,main{background:white;padding:0;margin:auto;border:none;font-size:11pt}header{padding:2% 0}}
            </style></head><body><main><header>
            <svg width="56" height="69" viewBox="0 0 42 52" aria-hidden="true"><path d="M2 3Q21 0 40 3V26Q38 40 21 50Q4 40 2 26Z" fill="#7b2720" stroke="#d9b77d" stroke-width="2"/><path fill="#e2c18c" d="M6 7H13V13H18V7H24V13H29V7H36V19H33V32H25V26Q21 19 17 26V32H9V19H6Z"/></svg><br>
            """);
        Add("small","WARBAND CHRONICLE");
        Add("h1",last.Player);
        Add("h3",last.Campaign);
        Add("p",DateOf(first)+" — "+DateOf(last));
        if(html)pages.Append("</header>");
        Add("h2","I · The opening record");
        Add("p",$"At the beginning of this account, {first.Player} was level {first.Level}. Our company numbered {Digits(first.MemberCount)} and the treasury held {Coins(first.Gold)}.");
        if(book.Realms[0].Allegiance is {} allegiance)Add("p","Recorded allegiance · "+allegiance);
        Add("h2","II · Our company");
        Add("p",$"Our largest company numbered {Digits(path.Max(s=>s.Info.MemberCount))}. By the closing record we numbered {Digits(last.MemberCount)} and held {Count(last.PrisonerCount,"prisoner")}.");
        foreach(var stack in path[^1].Stacks.Where(t=>!t.IsPrisoner))Add("p",$"{stack.Name} · {Digits(stack.Count)}");
        if(Provisions.Points(first.Morale) is int start && Provisions.Points(last.Morale) is int end)
            Add("p",$"Morale · {start} at the opening, {end} at the close.");
        Add("h2","III · The treasury");
        Add("p",$"We recorded a low of {Coins(path.Min(s=>s.Info.Gold))} and a high of {Coins(path.Max(s=>s.Info.Gold))}. At the close, we held {Coins(last.Gold)} with weekly wages of {Coins(last.WeeklyWages)}.");
        Add("h2","IV · Lords and lands");
        var lands=book.Realms[^1];
        if(lands.Personal is int held)Add("p",$"Personal holdings · {Count(held,"fief")}");
        if(lands.Allegiance!=null)Add("p",$"{lands.Allegiance} · {lands.Territory?.ToString() ?? "unknown"} settlements");
        int transfers=path.Skip(1).Sum(s=>s.Transfers?.Count(t=>t.Kingdom!=null)??0);
        Add("p",$"We recorded {Count(transfers,"change")} of political control between saves. The same place may appear more than once.");
        if(html && options.Map && map!=null) Sketch(pages,map);
        foreach(var m in book.Firsts.Skip(1)) Add("p",$"{DateOf(path[m.Position].Info)} · First recorded {m.Label.ToLowerInvariant()} · {m.Value}");
        if(options.Full) {
            Add("h2","V · The journal");
            for(int i=0;i<path.Length;i++) {
                stop.ThrowIfCancellationRequested();
                var s=path[i];var entry=new Entry(s,i==0?null:path[i-1]);
                if(html) pages.Append("<article>");
                Add("h3",DateOf(s.Info)+" · "+(i==0?"Opening record":entry.Heading));
                if(i>0) Add("p",entry.Summary());
                Add("p",$"Level {s.Info.Level} · {Coins(s.Info.Gold)} · {Count(s.Info.MemberCount,"member")} · morale {Provisions.Points(s.Info.Morale)?.ToString()??"—"}");
                foreach(var q in entry.Quests.Where(q=>q.Before.State!=q.After.State))
                    Add("p",q.Title+" · "+(q.After.State=="completedSuccessfully"?"completed":q.After.State));
                if(options.Detail && i>0) {
                    foreach(var change in s.Politics??[])Add("p",Politics(change));
                    foreach(var t in s.Transfers??[])Add("p",t.Name+" · "+string.Join(" · ",new[]{
                        t.Kingdom==null?null:"Control "+t.Kingdom,t.Holder==null?null:"Holder "+t.Holder}.OfType<string>()));
                }
                if(options.Notes && s.Note!=null)Add("blockquote","Personal note\n"+s.Note);
                if(html)pages.Append("</article>");
            }
        }
        if(options.Statistics){
            Add("h2","Personal records");
            foreach(var item in book.Best)Add("p",$"{item.Label} · {item.Value} · {DateOf(path[item.Position].Info)}");
        }
        Add("h2","At the close");
        Add("p",$"{DateOf(last)} · Level {last.Level} · {Digits(last.Experience)} XP");
        Add("p",$"This account uses {Count(path.Length,"saved record")} on one timeline. A first observation may be later than the event. Intervening events and their causes are unknown.");
        Add("small",$"Compiled {DateTime.Now:yyyy-MM-dd} · Warband Chronicle");
        if(html)pages.Append("</main></body></html>");
        return pages.ToString();
    }

    static void Sketch(StringBuilder b,Sheet map) {
        var points=map.Locations.Where(Relief.Located).ToArray();
        if(points.Length==0)return;
        double x=points.Min(s=>s.X!.Value),y=points.Max(s=>s.Y!.Value);
        double scale=Math.Min(670/Math.Max(1,points.Max(s=>s.X!.Value)-x),360/Math.Max(1,y-points.Min(s=>s.Y!.Value)));
        b.Append("<h3>Settlement positions at the close</h3><svg viewBox='0 0 700 390' width='100%'>");
        foreach(var p in points){
            int a=(int)(15+(p.X!.Value-x)*scale),c=(int)(15+(y-p.Y!.Value)*scale);
            uint colour=(map.Kingdoms.FirstOrDefault(k=>k.Id==p.FactionId)?.Colour??0x998877)&0xffffff;
            b.Append($"<circle cx='{a}' cy='{c}' r='{(p.Kind=="Town"?6:p.Kind=="Castle"?4:2)}' fill='#{colour:x6}' stroke='#422' stroke-width='.6'><title>")
                .Append(WebUtility.HtmlEncode(p.Name+" · "+p.Kingdom)).Append("</title></circle>");
        }
        b.Append("</svg><p>Large marks indicate towns, medium marks castles and small marks villages. Colour shows the recorded kingdom.</p>");
    }

    public static RenderTargetBitmap Card(Records book,string alias,bool money,bool lands)
    {
        var save=book.Path[^1].Info;
        var panel=new StackPanel {Width=1520,Spacing=25,VerticalAlignment=VerticalAlignment.Center};
        void Line(string text,int size,IBrush color) {
            var label=Text(text,size,color,true);
            label.TextAlignment=TextAlignment.Center;
            label.MaxLines=1;
            label.TextWrapping=TextWrapping.NoWrap;
            label.TextTrimming=TextTrimming.CharacterEllipsis;
            panel.Children.Add(label);
        }
        var crest=BookArt.Crest();crest.Width=82;crest.Height=104;
        panel.Children.Add(crest);
        Line("W A R B A N D   C H R O N I C L E",38,Wine);
        Line(string.IsNullOrWhiteSpace(alias)?"A company of Calradia":alias,94,Brown);
        Line(Entry.Date(save)+"    ✦    Level "+save.Level,54,Wine);
        panel.Children.Add(DoubleRule());
        Line($"Largest company   ·   {Digits(book.Path.Max(s=>s.Info.MemberCount))}",48,Brown);
        if(money)Line("Treasury   ·   "+Coins(save.Gold),48,Brown);
        if(lands && book.Realms[^1].Personal is int count)Line("Personal fiefs   ·   "+Digits(count),48,Brown);
        Line(Count(book.Path.Length,"saved record"),36,Blue);
        var canvas=new Border {Width=1920,Height=1080,BorderBrush=Wine,BorderThickness=new(22),
            Background=new ImageBrush(BookArt.DialogPaper){Stretch=Stretch.Fill},Padding=new(50),
            Child=new Border{BorderBrush=Brown,BorderThickness=new(3),Child=panel}};
        canvas.Measure(new Size(1920,1080));canvas.Arrange(new Rect(0,0,1920,1080));
        var bitmap=new RenderTargetBitmap(new PixelSize(1920,1080),new Vector(96,96));
        bitmap.Render(canvas);
        return bitmap;
    }
}
