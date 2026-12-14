using System.Net;
using System.Text;
using Avalonia.Platform;
using SkiaSharp;
using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

static class CampaignBook
{
    const string Style="""
        <!doctype html><html lang="en"><head><meta charset="utf-8">
        <meta name="viewport" content="width=device-width,initial-scale=1">
        <meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src data:; style-src 'unsafe-inline'">
        <title>Warband Chronicle · Campaign book</title><style>
        *{box-sizing:border-box}body{margin:0;background:#322118;color:#372319;font:19px/1.58 Georgia,Sylfaen,serif}
        main{max-width:54rem;margin:auto;background:#fcf5df;box-shadow:0 0 45px #160f0a;overflow-wrap:anywhere}
        header{text-align:center;padding:11% 12%;outline:6px double #a27330;outline-offset:-22px;position:relative;
        background:radial-gradient(ellipse,#fff8e6,#efdaa9);border:7px solid #65251a;min-height:40em;display:flex;
        flex-direction:column;align-items:center;justify-content:center}
        header>*{max-width:100%}.vine{position:absolute;width:10%;top:19%;height:62%;mask-image:linear-gradient(transparent,#000 7%,#000 93%,transparent);
        mix-blend-mode:multiply;object-fit:fill}.left{left:3.5%}.right{right:3.5%;transform:scaleX(-1)}
        header svg{width:4em;height:auto;margin:0 auto 1.6em}strong,small{color:#75261d;text-transform:uppercase;font-weight:normal;letter-spacing:.14em;font-size:.76em}
        h1,h2,h3{font-weight:normal;line-height:1.13;color:#78291e;break-after:avoid}
        h1{font-size:clamp(2.4em,6vw,3.45em);margin:.32em 0}header i{font-size:1.15em;color:#324a45}
        header p{margin:.6em 0}.rule{width:12em;margin:1em auto;display:flex;align-items:center;gap:12px;color:#9c6932}
        .rule:before,.rule:after{content:"";flex:1;height:3px;border-block:1px solid #ae813b}
        .copy{padding:3% 9% 8%}h2{text-align:center;margin:1.65em 0 .62em;font-size:1.78em}
        h2{break-inside:avoid;page-break-inside:avoid}h2 span{break-after:avoid;display:block;letter-spacing:.25em;color:#876227;font-size:.52em;margin-bottom:.45em}
        h3{font-size:1.1em;margin:1em 0 .38em;font-style:italic}p{margin:.35em 0 .64em;orphans:2;widows:2}
        .opening:first-letter{float:left;font-size:3.5em;line-height:.81;padding:.08em .09em 0 0;color:#85281b}
        figure{margin:1.45em 0;break-inside:avoid}figure img{display:block;width:100%;height:auto}
        figcaption{text-align:center;font-size:.86em;font-style:italic;color:#5e4731;padding-top:.45em}
        table{width:100%;border-collapse:collapse;margin:.6em 0 1.1em;font-size:.91em;line-height:1.4}
        th,td{text-align:left;border-bottom:1px solid #ceaf80;padding:.36em .48em;vertical-align:top}
        th{color:#77291e;border-top:3px double #9a723d}thead{display:table-header-group}tr{break-inside:avoid}
        td:last-child{text-align:right}article{border-top:1px solid #b7945c;margin:.7em 0;padding-top:.1em}
        article h3{margin:.65em 0 .28em}article p{margin:.18em 0}.brief,footer{break-inside:avoid}
        .roll{columns:2;column-gap:1.8em;column-rule:1px solid #d5bd96;font-size:.87em;line-height:1.4}
        .roll p{break-inside:avoid;padding:.25em 0;border-bottom:1px dotted #d6bf92}
        blockquote{margin:.65em 0;padding:.2em 1em;border-left:3px solid #a37738;color:#36473c;white-space:pre-wrap;font-style:italic}
        footer{margin-top:1.4em;text-align:center}footer p{font-size:.9em}footer small{display:block;letter-spacing:0;text-transform:none;color:#624934;font-size:.84em}
        @media(max-width:600px){body{font-size:16px}.roll{columns:1}.copy{padding:4% 6%}header{padding:14% 15%;min-height:35em}h1{font-size:2em}table{font-size:.83em}}
        @page{margin:17mm 17mm 18mm;@bottom-center{content:counter(page);font:10pt Georgia;color:#754429}}
        @page:first{@bottom-center{content:none}}
        @media print{body,main{font-size:11pt;line-height:1.39;background:white;box-shadow:none;margin:0;max-width:none}
        header{background:white;break-after:page;min-height:0;height:222mm;padding:8% 14%;border-width:2pt;outline-offset:-9pt}
        .vine{width:10%;top:24%;height:52%}h1{font-size:2.8em}.copy{padding:0}
        h2{margin:1.1em 0 .5em;font-size:1.56em}h2 span{margin-bottom:.25em}
        article{margin:.46em 0}article h3{margin:.4em 0 .2em}figure{margin:.65em auto;width:92%}
        td,th{padding:.25em .4em}.roll{font-size:9.6pt;columns:2}.roll p{padding:.12em 0}
        .paired figure{width:69%;margin:.32em auto}.paired figcaption{font-size:9pt;padding-top:.1em}
        .paired h2{margin:.55em 0 .3em}.paired p{font-size:10pt;margin:.15em 0}
        .paired{break-before:page}
        table:has(+ footer){break-after:avoid}table:has(+ footer) tr:nth-last-child(-n+4){break-after:avoid}
        footer{margin-top:.55em}footer .rule{margin:.42em auto}footer h3{margin-top:.4em}}
        header.long h1{font-size:1.85em}header.long i{font-size:1em}
        header.long{height:auto;min-height:35em;padding-inline:16%}
        </style></head><body><main>
        """;
    static string Illumination()
    {
        // Only the decorated margin of the public-domain manuscript leaf.
        using var file=AssetLoader.Open(new Uri("avares://WarbandChronicle/Assets/leaf.jpg"));
        using var original=SKImage.FromEncodedData(file);
        using var margin=original.Subset(SKRectI.Create((int)(original.Width*.047),(int)(original.Height*.14),
            (int)(original.Width*.21),(int)(original.Height*.55)));
        using var data=margin.Encode(SKEncodedImageFormat.Jpeg,90);
        return "data:image/jpeg;base64,"+Convert.ToBase64String(data.ToArray());
    }
    static string Crest()
    {
        using var file=AssetLoader.Open(new Uri("avares://WarbandChronicle/Assets/crest.svg"));
        using var reader=new StreamReader(file);
        return reader.ReadToEnd();
    }
    const string Rule="<div class=rule aria-hidden=true>◆</div>";
    static string[] Numerals=["I","II","III","IV","V","VI","VII"];

    public static string Compose(Account a,bool html,CampaignPrint art,CancellationToken stop,Action<string,string>? preview=null)
    {
        var buffer=new StringBuilder();
        var show=a.Show;
        bool complete=show.Edition==Edition.Complete;
        var path=a.Path;
        var first=a.Start;
        var last=a.End;
        int chapter=0;
        void Check() {
            stop.ThrowIfCancellationRequested();
            if(buffer.Length>16_000_000)throw new IOException("Choose a shorter date range.");
        }
        void Tag(string markup){if(html)buffer.Append(markup);}
        void Add(string tag,string text,string attr=""){
            Check();
            if(tag!="th" && tag!="td" && tag!="h2")preview?.Invoke(tag,text);
            if(html)buffer.Append('<').Append(tag).Append(attr).Append('>').Append(WebUtility.HtmlEncode(text)).Append("</").Append(tag).AppendLine(">");
            else buffer.AppendLine(text).AppendLine();
        }
        void Para(string text)=>Add("p",text);
        void Section(string title) {
            string n=Numerals[chapter++];preview?.Invoke("h2",n+" · "+title);
            if(html)Tag($"<h2><span>— {n} —</span>{title}</h2>");else Add("h2",n+". "+title);
        }
        void Table(string[] labels,IEnumerable<string[]> rows) {
            Tag("<table><thead><tr>");
            if(html)foreach(string label in labels)Add("th",label);
            else buffer.AppendLine(string.Join("  /  ",labels));
            Tag("</tr></thead><tbody>");
            foreach(var row in rows) {
                Check();Tag("<tr>");preview?.Invoke("tr",string.Join("   ·   ",row));
                if(html)foreach(string value in row)Add("td",value);
                else buffer.AppendLine(string.Join("  ·  ",row));
                Tag("</tr>");
            }
            Tag("</tbody></table>");buffer.AppendLine();
        }
        void Plate(Sheet snapshot,string label) {
            if(!html || !show.Map || !snapshot.Locations.Any(Relief.Located))return;
            Check();
            var data=Convert.ToBase64String(art.Illustration(snapshot));
            preview?.Invoke("map",data);
            Tag("<figure><img alt=\""+label+"\" src=\"data:image/jpeg;base64,"+data+"\">");
            Add("figcaption",label+"   ·   "+Account.Stamp(snapshot.Info)+"   ·   "+art.MapNote+
                (show.Holdings && snapshot.Locations.Any(p=>p.Lord==0)?"   ·   Rings mark personal holdings":""));
            Tag("</figure>");
        }
        Check();Tag(Style);Tag(a.Heading.Length>38 || a.Byline.Length>96?"<header class=long>":"<header>");
        if(html) {
            var vine=Illumination();
            foreach(string side in new[]{"left","right"})Tag($"<img class=\"vine {side}\" alt=\"\" src=\"{vine}\">");
            Tag(Crest());
        }
        Add("strong",complete?"The Complete Record":"The Chronicle");
        Add("h1",a.Heading);
        if(a.Byline.Length>0)Add("i",a.Byline);
        Tag(Rule);
        Para(a.Range);
        if(a.Allegiance!=null)Add("i",a.Allegiance);
        Tag(Rule);
        Add("small",a.Fiction?"Warband Chronicle · Fictional campaign":"Warband Chronicle");
        Tag("</header><div class=copy>");
        Section("The beginning");
        var opening=new List<string>();
        if(show.Level)opening.Add($"at level {first.Level}");
        if(show.Money)opening.Add("with "+Coins(first.Gold));
        string name=a.Name.Length>0?a.Name:"our company";
        Add("p",$"The journal opens on {Entry.Date(first)} at {first.CampaignTime}. "+
            (opening.Count>0?$"We find {name} {string.Join(" ",opening)}.":$"Here begins the account of {name}.")," class=opening");
        if(a.Active(a.Opening) is int kingdoms)
            Para("The register lists "+Count(kingdoms,"active kingdom")+
                (a.History.Realms[0].Allegiance is string k?". Our allegiance was to "+a.Safe(k):"")+".");
        if(show.Army){
            var ranks=path[0].Stacks.Where(t=>!t.IsPrisoner && t.TroopId!=0 && t.Count>0).ToArray();
            if(first.MemberCount==1)Para("At the first entry we travelled alone.");
            else if(ranks.Length>0) {
                var roster=ranks.OrderByDescending(t=>t.Count).Select(t=>a.Safe(t.Name)+" × "+Digits(t.Count));
                Para("On the first roll we find "+string.Join(", ",roster.Take(complete?int.MaxValue:5))+
                    (!complete && ranks.Length>5?$" and {Count(ranks.Length-5,"other troop type")}":"")+".");
            }
        }
        if(path.Length>1 && show.Army) {
            Section("The company");
            long peak=path.Max(s=>s.Info.MemberCount);
            if(first.MemberCount!=last.MemberCount)
                Para($"Our company {(last.MemberCount>first.MemberCount?"grew":"fell in strength")} from {Account.WithArticle(first.MemberCount)} to {Account.WithArticle(last.MemberCount)}"+
                    (first.CampaignDate==last.CampaignDate?" in the course of the day.":"."));
            else Para($"The first and last rolls both show {Count(last.MemberCount,"member")}.");
            if(peak>Math.Max(first.MemberCount,last.MemberCount))Para($"At its largest, the company numbered {Digits(peak)}.");
            if(path[^1].Info.PrisonerCount>0)Para($"At the close we held {Count(last.PrisonerCount,"prisoner")}.");
            var companion=a.History.Firsts.FirstOrDefault(d=>d.Label=="Companion");
            if(companion!=null)Para("We first find "+a.Safe(companion.Value)+" on the roll dated "+Entry.Date(path[companion.Position].Info)+".");
            var headers=new List<string>{"Roll","Strength","Morale"};
            if(show.Money)headers.Add("Weekly pay");
            var select=path.Select((s,i)=>(s.Info,i)).Where(x=>x.i==0||x.i==path.Length-1||
                x.Info.MemberCount==peak || (Provisions.Points(x.Info.Morale) is int now && Provisions.Points(path[x.i-1].Info.Morale) is int prior && Math.Abs(now-prior)>=10))
                .DistinctBy(x=>(x.Info.MemberCount,Provisions.Points(x.Info.Morale),Pay:show.Money?x.Info.WeeklyWages:0)).Take(6).ToArray();
            if(select.Length>1)Table(headers.ToArray(),select.Select(x=>{
                var row=new List<string>{Account.Stamp(x.Info),Digits(x.Info.MemberCount),Provisions.Points(x.Info.Morale)?.ToString()??"—"};
                if(show.Money)row.Add(Coins(x.Info.WeeklyWages));return row.ToArray();
            }));
        }
        bool estates=show.Holdings && a.History.Realms.Any(r=>r.Personal>0);
        if((show.Money && path.Length>1)||estates) {
            Section(show.Money ? estates?"Wealth and possessions":"The treasury":"Our holdings");
            if(show.Money) {
                var high=path.MaxBy(s=>s.Info.Gold)!.Info;
                var low=path.MinBy(s=>s.Info.Gold)!.Info;
                if(low.Gold==high.Gold)Para($"Each balance was {Coins(high.Gold)}.");
                else Para($"The highest balance was {Coins(high.Gold)} on {Account.Stamp(high)}. "+
                    $"The lowest was {Coins(low.Gold)} on {Account.Stamp(low)}.");
            }
            if(estates) {
                var held=a.Closing.Locations.Where(p=>p.Lord==0).ToArray();
                if(held.Length>0)Para("At the close we held "+string.Join(", ",held.Select(p=>a.Safe(p.Name)))+" in our own name.");
                else Para("Our personal holdings appear in earlier entries.");
            }
        }
        var active=a.Closing.Kingdoms.Where(k=>k.Active==true).ToArray();
        if(show.Kingdoms && active.Length>0) {
            Section("Lords and kingdoms");
            if(a.Allegiance!=null)Para(a.Last.Rules?$"At the close, we ruled {a.Allegiance}.":$"At the close, our allegiance was to {a.Allegiance}.");
            if(a.Vassals is int n)Para(Count(n,"vassal")+" served the crown at the last count.");
            string Office(long? id)=>id switch {
                0=>"Our character",-1=>"Vacant",null=>"—",_=>a.Nobles.Rows.FirstOrDefault(r=>r.Noble.TroopId==id) is {} r?a.Safe(r.Noble.Name):"—"
            };
            Table(["Realm at the close","Ruler","Marshal"],active.Select(k=>new[]{a.Safe(k.Name),Office(k.Leader),Office(k.Marshal)}));
            if(show.Reputation) {
                var relations=a.Nobles.Rows.Select(r=>r.Noble).Where(n=>n.Active==true && n.Relation!=null && n.Relation!=0).ToArray();
                var strongest=relations.OrderByDescending(n=>Math.Abs((double)n.Relation!.Value)).Take(3).ToArray();
                if(strongest.Length>0)Para("The lords who felt most strongly about us · "+string.Join(", ",
                    strongest.Select(n=>a.Safe(n.Name)+" ("+Signed(n.Relation)+")"))+".");
            }
        }
        bool maps=html && a.Geography;
        var moves=path.Skip(1).SelectMany(s=>s.Transfers??[]).Where(t=>t.Kingdom!=null).ToArray();
        if(maps || (show.Kingdoms && moves.Length>0)) {
            bool same=a.Opening.Locations.Length==a.Closing.Locations.Length && a.Closing.Locations.All(p=>
                a.Opening.Index.TryGetValue(p.Code,out var before) && (!show.Kingdoms || before.FactionId==p.FactionId) &&
                (!show.Holdings || (before.Lord==0)==(p.Lord==0)));
            bool pair=maps && path.Length>1 && !same && a.Opening.Locations.Any(Relief.Located);
            if(pair)Tag("<section class=paired>");
            Section("The lands of "+a.World);
            if(show.Kingdoms && moves.Length>0)
                Para($"We recorded {Count(moves.Length,"change")} of political control across {Count(moves.DistinctBy(t=>t.Code).Count(),"settlement")}."+
                    (a.Unified?" By the closing entry one kingdom controlled all 180 settlements.":""));
            if(pair)Plate(a.Opening,"Opening map");
            if(show.Kingdoms && moves.Length>0 && !complete) {
                var towns=moves.Where(t=>t.Kind=="Town").DistinctBy(t=>t.Code).Take(5).ToArray();
                if(towns.Length>0)Para("Towns that changed allegiance include "+string.Join(", ",towns.Select(t=>a.Safe(t.Name)))+".");
            }
            if(maps)Plate(a.Closing,path.Length==1?"The recorded lands":same?"Same distribution at both dates":"Closing map");
            if(show.Kingdoms && a.Last.Rules && a.Last.Territory is int held)
                Para("Under our kingdom’s rule at the close · "+Count(held,"settlement")+
                    (a.Unified?"   /   "+Account.Kinds(a.Closing.Locations):"")+".");
            if(pair)Tag("</section>");
        }
        bool began=false;
        for(int i=0;show.Journal && i<path.Length;i++){
            Check();
            var item=path[i];
            var passages=a.Events(i,complete);
            var chosen=complete ? passages : passages.Where(p=>p.Weight>=25 && p.Key!="start" &&
                !(p.Key=="party" && passages.Any(q=>q.Key.StartsWith("troop/") && q.Weight>=70)))
                .OrderByDescending(p=>p.Weight).DistinctBy(p=>p.Key switch {
                    _ when p.Key.StartsWith("warBegan/") || p.Key.StartsWith("peaceEstablished/")=>"war",
                    _ when p.Key.StartsWith("marshalChanged/")=>"marshal",
                    _=>p.Key
                }).Take(5).ToList();
            var note=show.Notes && !string.IsNullOrWhiteSpace(item.Note)?a.Safe(item.Note):null;
            if(!complete && note==null && chosen.Count==0)continue;
            if(!began){Section("The journal");began=true;}
            bool small=chosen.Count<=4 && chosen.Sum(p=>p.Text.Length)+(note?.Length??0)<450;
            Tag(small?"<article class=brief>":"<article>");
            Add("h3",Account.Stamp(item.Info));
            if(complete) {
                var totals=new List<string>();
                if(show.Level)totals.Add("Level "+item.Info.Level);
                if(show.Army){
                    totals.Add(Count(item.Info.MemberCount,"member"));
                    if(Provisions.Points(item.Info.Morale) is int morale)totals.Add("Morale "+morale);
                    if(item.Info.PrisonerCount>0)totals.Add(Count(item.Info.PrisonerCount,"prisoner"));
                }
                if(show.Money)totals.Add(Coins(item.Info.Gold));
                if(totals.Count>0)Para(string.Join("   ·   ",totals));
                if(totals.Count==0 && chosen.Count==0 && note==null)Para("No additional details selected.");
            }
            foreach(var p in chosen.Where(p=>!p.Key.StartsWith("place/",StringComparison.Ordinal)))Para(p.Text);
            if(note!=null)Add("blockquote","Personal note\n"+note);
            var changes=chosen.Where(p=>p.Key.StartsWith("place/",StringComparison.Ordinal)).ToArray();
            if(changes.Length>0) {
                Tag("<div class=roll>");
                foreach(var p in changes)Para(p.Text);
                Tag("</div>");
            }
            Tag("</article>");
        }
        if(show.Statistics){
            var highlights=a.History.Best.Where(r=>r.Label switch{
                "Highest experience" or "Highest level"=>show.Level,
                "Highest weekly wages"=>show.Army && show.Money,
                "Greatest wealth" or "Lowest wealth" or "Largest change in gold"=>show.Money,
                "Highest honour" or "Highest renown"=>show.Reputation,
                "Most personal fiefs"=>show.Holdings,
                "Largest territory under your rule" or "Most settlements in one kingdom"=>show.Kingdoms,
                "Most prisoners" or "Largest company" or "Highest morale" or "Lowest morale"
                    or "Largest company increase" or "Largest company decrease"=>show.Army,
                _=>false
            }).Where(r=>complete || r.Value!="0").ToArray();
            var firsts=a.History.Firsts.Where(r=>complete && r.Label!="Earliest save" && (r.Category switch {
                "Army"=>show.Army, "Quests"=>show.Milestones, "Politics"=>show.Kingdoms,
                "Holdings"=>show.Holdings, "Personal"=>show.Level, _=>false
            })).ToArray();
            if(highlights.Length>0 || firsts.Length>0){
                Section("Personal records");
                if(firsts.Length>0)Table(["On the record","First observed","Detail"],firsts.Select(x=>new[]{
                    x.Label switch {
                        "Your kingdom"=>"Our own kingdom","Kingdom growth"=>"Territory grew to",
                        "All 180 settlements under your rule"=>"All 180 under one crown",_=>x.Label
                    },Account.Stamp(path[x.Position].Info),a.Safe(x.Category=="Quests"?Account.QuestTitle(x.Value):x.Value)
                }));
                if(highlights.Length>0)Table(["Distinction","First observed","Value"],highlights.Select(x=>new[]{x.Label,Account.Stamp(path[x.Position].Info),x.Value}));
            }
        }
        Tag("<footer>");Tag(Rule);
        var close=new List<string>{Account.Stamp(last)};
        if(show.Level)close.Add("Level "+last.Level);
        if(show.Money)close.Add(Coins(last.Gold));
        if(show.Army)close.Add(Count(last.MemberCount,"member"));
        Add("h3","At the close");
        Para(string.Join("   ·   ",close));
        Add("small",Count(path.Length,"saved record")+" on one timeline. Dates mark observations. Changes between saves do not establish when or why an event occurred.");
        Tag("</footer></div></main></body></html>");
        Check();
        return buffer.ToString();
    }
}
