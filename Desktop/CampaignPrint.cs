using SkiaSharp;
using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

sealed partial class CampaignPrint
{
    public byte[] Picture(Format format)
    {
        bool tall=format==Format.Portrait;
        int width=tall?1080:1920, height=tall?1350:1080;
        using var bitmap=new SKBitmap(width,height);
        using var canvas=new SKCanvas(bitmap);
        c=canvas;Paper(width,height);
        bool pair=format==Format.Comparison;
        if(pair && !account.Comparison)throw new InvalidOperationException("Choose two records with political maps.");
        string title=pair && string.IsNullOrWhiteSpace(account.Show.Title) ?
            account.World+" Through the Years" : account.Heading;
        string byline=account.Byline;
        if(pair && account.Name.Length>0 && string.IsNullOrWhiteSpace(account.Show.Title))
            byline=string.Join("   ·   ",new[]{account.Name,byline}.Where(t=>t.Length>0));
        var centre=width/2f;
        // The small castle device belongs to Chronicle, never to a player or faction.
        float outer=tall?112:278;
        foreach(float side in new[]{outer,width-outer}){
            Flourish(side,100,tall?.55f:1.4f);
            Shield(side,94,tall?69:95);
        }
        Label(title,centre,byline.Length>0?94:108,tall?64:76,tall?736:1040,Wine);
        if(byline.Length>0)Label(byline,centre,130,tall?30:32,tall?735:1030,Brown);
        Label(account.Range,centre,byline.Length>0?167:150,tall?32:31,width-180,Night);
        Rule(74,width-74,byline.Length>0?182:165);
        stop.ThrowIfCancellationRequested();
        if(pair)Comparison();
        else if(tall)Portrait();
        else Landscape();
        stop.ThrowIfCancellationRequested();
        return Encode(bitmap);
    }

    void MapCaption(float x,float y,float width)
    {
        string mark=account.Show.Holdings && account.Closing.Locations.Any(p=>p.Lord==0) ? "   ·   Ringed places are ours" : "";
        Label(StampForMap(account.End)+"   /   "+MapNote+mark,x,y,24,width,Night);
    }
    static string StampForMap(SnapshotInfo i)=>Entry.Date(i)+"   "+i.CampaignTime;
    string RollTitle => account.Last.Rules && account.Show.Kingdoms ? "The royal register" :
        account.Show.Army ? "The company roll" : "The campaign record";
    string? Highlight => account.Allegiance ?? (account.Show.Milestones ?
        account.Path[^1].QuestStates.FirstOrDefault(q=>q.State=="active") is {} q ?
            "In hand · "+account.Safe(Account.QuestTitle(q.Title)) : null : null);

    void Ledger(float x,float top,float width,float height)
    {
        float mid=x+width/2;
        Flourish(mid,top+20,.95f);
        Label(RollTitle,mid,top+82,53,width,Wine);
        var rows=account.Figures().Take(7).ToList();
        string? highlight=Highlight;
        if(highlight!=null)Label(highlight,mid,top+127,33,width,Night);
        float y=top+(highlight==null?100:150);
        float gap=Math.Min(72,(top+height-y-85)/Math.Max(1,rows.Count));
        if(rows.Count==0) {
            Label(account.Range,mid,y+95,36,width,Brown);
            Label(Count(account.Path.Length,"saved record"),mid,y+166,34,width,Wine);
            y+=225;
        }
        foreach(var (label,value) in rows) {
            Line(x,y,x+width,y,Gold.WithAlpha(150));
            Diamond(x,y,3,Gold);Diamond(x+width,y,3,Gold);
            Label(label,x+8,y+gap*.66f,33,width*.51f,Brown,SKTextAlign.Left);
            Label(value,x+width-8,y+gap*.66f,36,width*.46f,Wine,SKTextAlign.Right);
            y+=gap;
        }
        Rule(x,x+width,y);
        var text=account.Caption??Count(account.Path.Length,"saved record");
        float bottom=top+height;
        Label(text,mid,(y+bottom)/2+(account.Show.Kingdoms && account.Unified?-6:10),34,width,Night);
        if(account.Show.Kingdoms && account.Unified) Label(Account.Kinds(account.Closing.Locations),mid,bottom-4,27,width,Brown);
    }

    void Landscape()
    {
        if(account.Geography) {
            Map(account.Closing,SKRect.Create(76,206,990,660));
            MapCaption(571,902,990);
            Ledger(1130,205,693,685);
        }else{
            Frontispiece(571,526,920);
            Ledger(1110,205,700,676);
        }
        Ribbon(1920,930,4);
    }

    void Portrait()
    {
        if(account.Geography){
            Map(account.Closing,SKRect.Create(65,205,950,637),true);
            MapCaption(540,880,950);
        } else Frontispiece(540,525,900);
        string? title=account.Allegiance??account.Caption??RollTitle;
        Label(title,540,936,46,940,Wine);
        var rows=account.Figures().Take(6).ToList();
        if(rows.Count==0)rows.Add(("Journal",Count(account.Path.Length,"saved record")));
        for(int j=0;j<rows.Count;j++) {
            var (label,value)=rows[j];
            float x=j%2==0?68:563,y=965+(j/2)*52;
            Line(x,y,x+449,y,Gold);
            Label(label,x,y+36,29,235,Brown,SKTextAlign.Left);
            Label(value,x+449,y+36,32,202,Wine,SKTextAlign.Right);
        }
        Ribbon(1080,1143,3);
    }

    void Frontispiece(float x,float y,float w)
    {
        Flourish(x,y-180,2);
        Shield(x,y-45,218);
        Label(account.Fiction?"Fictional history":"The chronicle",x,y+144,58,w,Wine);
        Label(account.Range,x,y+203,32,w,Brown);
        Flourish(x,y+275,1.35f);
    }

    void Ribbon(float width,float top,int limit)
    {
        var leaves=account.Show.Milestones ? account.Timeline(limit) : [];
        if(account.Show.Notes && account.Path.LastOrDefault(s=>!string.IsNullOrWhiteSpace(s.Note)) is {} note){
            if(leaves.Count==limit)leaves.RemoveAt(leaves.Count-1);
            leaves.Add(new(0,"Personal note",account.Safe(note.Note!)));
        }
        bool tall=width==1080;
        Line(70,top,width-70,top,Gold,2);
        float gap=(width-140)/Math.Max(1,leaves.Count);
        for(int i=0;i<leaves.Count;i++){
            var leaf=leaves[i];
            float x=70+gap*(i+.5f);
            Diamond(x,top,10,Wine);Diamond(x,top,4,Vellum);
            Label(leaf.Date,x,top+(tall?44:34),tall?33:26,gap-14,Wine);
            float size=tall?34:29;
            var lines=CaptionLines(leaf,gap-18,size,tall);
            if(lines.Length==1)Label(lines[0],x,top+(tall?96:67),size,gap-14,Brown);
            else {
                Label(lines[0],x,top+82,size,gap-14,Brown);
                Label(lines[1],x,top+118,size,gap-14,Brown);
            }
        }
        if(leaves.Count==0) {
            Label(Count(account.Path.Length,"saved record")+"   ·   "+Account.Stamp(account.End),width/2,top+49,31,width-250,Night);
        }
        Signature(width,top+(tall?152:100));
    }

    internal string[] CaptionLines(Leaf leaf,float width,float size,bool tall)
    {
        string text=leaf.Text.ReplaceLineEndings(" ");
        using var font=Font(text,size);
        if(font.MeasureText(text)<=width)return [text];
        // Balance two whole lines on mobile. Only a personal note may be excerpted.
        if(tall && text.Length<250) {
            var split=text.Select((c,i)=>(c,i)).Where(t=>t.c==' ' && t.i>0 && t.i<text.Length-1)
                .Select(t=>new[]{text[..t.i].TrimEnd(),text[(t.i+1)..].TrimStart()})
                .MinBy(parts=>Math.Max(font.MeasureText(parts[0]),font.MeasureText(parts[1])));
            if(split!=null && split.All(line=>font.MeasureText(line)<=width*1.06f))return split;
        }
        if(leaf.Summary!=null && tall && font.MeasureText(leaf.Summary)>width)
            return CaptionLines(leaf with{Text=leaf.Summary,Summary=null},width,size,true);
        return [leaf.Summary??text];
    }

    void Signature(float w,float y){
        string signature=account.Fiction?"WARBAND  CHRONICLE     /     FICTIONAL EXAMPLE":"W A R B A N D     C H R O N I C L E";
        float half=account.Fiction?268:208;
        Label(signature,w/2,y,21,2*half-30,Wine);
        Line(74,y-7,w/2-half,y-7,Gold);Line(w/2+half,y-7,w-74,y-7,Gold);
        Diamond(w/2-half,y-7,5,Night);Diamond(w/2+half,y-7,5,Night);
    }

    void Comparison()
    {
        void Panel(Sheet map,Lands land,int x)
        {
            float mid=x+427;
            Label(Account.Stamp(map.Info),mid,233,36,850,Wine);
            Map(map,SKRect.Create(x,264,854,632),true);
            var facts=new List<string>();
            if(account.Active(map) is int n)facts.Add(Count(n,"active kingdom"));
            if(land.Allegiance!=null && land.Territory is int t)facts.Add(account.Safe(land.Allegiance)+" · "+Count(t,"settlement"));
            Label(string.Join("   /   ",facts),mid,942,30,844,Brown);
        }
        Panel(account.Opening,account.History.Realms[0],78);
        Panel(account.Closing,account.Last,988);
        int changed=account.Closing.Locations.Count(s=>account.Opening.Index.TryGetValue(s.Code,out var a)&&s.KingdomChanged(a));
        string detail=Count(changed,"settlement")+(changed==1?" has":" have")+" different political control";
        if(!account.Closing.Locations.Any(s=>account.Opening.Index.TryGetValue(s.Code,out var a) && a.FactionId!=null && s.FactionId!=null))
            detail="No comparable observations";
        Label(detail+"   ·   "+MapNote,960,996,30,1700,Night);
        Signature(1920,1034);
    }
}
