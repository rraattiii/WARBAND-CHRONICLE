#!/usr/bin/env dotnet
#:property PublishAot=false
#:property RuntimeIdentifier=win-x64
#:property AssemblyName=Chronicle
#:property NuGetAudit=false
#:project ../Desktop/WarbandChronicle.csproj

using Avalonia;
using WarbandChronicle;
using System.Buffers.Binary;
using System.Diagnostics;

class ExportTests
{
    [STAThread]
    static void Main()
    {
        AppBuilder.Configure<App>().UseWin32().UseSkia().UseHarfBuzz().SetupWithoutStarting();
        int tests=0;
        void Check(bool ok,string label)
        {
            if(!ok)throw new Exception(label);
            tests++;
        }
        var hidden="Hidden traveller";
        Snapshot Moment(int n)=>new(
            new(n,"Private journal",n>1?n-1:null,"private hash","",100000L*n,
                "1258-05-19","12:00",hidden,n,600*n,41,44,932486+n,47,n+1,0,3555,.95f),
            [new(0,"player",hidden,1,0,false),new(1,"t","Hill Recruit",n,0,false)],
            [new(4,"q","A message",n==1?256:1536,1,[])],null,[],[],null,
            "Hidden traveller <script>alert(1)</script> · პირადი შენიშვნა");
        var office=new RealmChange("marshalChanged","North · Marshal changed from Vacant to The Warden.",14);
        var namesake=new RealmChange("allegianceChanged","Sir Rowan moved from North to South.",14,15);
        var earlier=Moment(1);
        var later=Moment(2) with {Politics=[office,office,namesake,namesake]};
        var empty=new Lands(null,null,null,null,null,false,false,null,null,0);
        var realm=new Kingdom(14,"north","Northern realm",0xff724426,false,0,1,1);
        var town=new Settlement("place","Hill Town","Town",14,"Northern realm",0,"player",hidden,
            50,1,null,null,null,0,null,null,null,4,20,null,null,null);
        var land=new Lands(1,"Hill Town",null,null,"Northern realm",false,false,1,1,1);
        Account Create(Snapshot[] series,Sharing choices,bool map=true)
        {
            var history=Records.Calculate(series,Enumerable.Repeat(map?land:empty,series.Length).ToArray());
            Sheet End(Snapshot x)=>new(x.Info,map?[town]:[],map?[realm]:[],[]);
            return new(history,choices,End(series[0]),End(series[^1]),new(series[^1].Info.Id,false,[],null,null),true);
        }
        var options=new Sharing(Edition:Edition.Complete,Holdings:true);
        var book=Create([earlier,later],options);
        string Write(Account a,bool html)
        {
            using var art=new CampaignPrint(a,null,default);
            return CampaignBook.Compose(a,html,art,default);
        }
        var text=Write(book,false);
        Check(!text.Contains(hidden) && !text.Contains("Private journal") && !text.Contains("private hash"),"privacy");
        Check(!text.Contains("denar") && !text.Contains("932,48") && !text.Contains("weekly wages"),"money");
        Check(!text.Contains("alert"),"notes excluded");
        Check(text.Split("is now marshal").Length==2,"single office change");
        Check(text.Split("We completed").Length==2,"single quest");
        Check(text.Split("Sir Rowan").Length==3,"same name, two observations");
        Check(book.Figures().Contains(("Personal holdings","1 fief")),"singular fief");
        Check(!book.Unified && book.Vassals==null && book.Last.Territory==1,"vassal territory");
        Check(!Write(Create([earlier],options),false).Contains("completed"),"one date, no future");
        Check(!Write(Create([later],options),false).Contains("marshal changed",StringComparison.OrdinalIgnoreCase),
            "no preceding event in subrange");
        var one=Create([earlier],options with{Alias="ნინო · Анна",Notes=true,Title="<img> & Ꜳ"},false);
        Check(!one.Geography && !one.Comparison && !one.Figures().Any(x=>x.Label=="Personal holdings"),"unrecorded");
        string html=Write(one,true);
        Check(!html.Contains(hidden) && html.Contains("ნინო") && html.Contains("Анна") &&
            html.Contains("&lt;script&gt;") && !html.Contains("<script>") && !html.Contains("<img>"),"alias and HTML encoding");
        Check(!html.Contains("<figure") && !html.Contains("file:/"),"no invented map or path");
        var without=Write(Create([earlier,later],options with{Journal=false,Notes=true}),false);
        Check(!without.Contains("We completed") && !without.Contains("alert") && without.Contains("Personal records"),"journal filter");
        Check(!Write(Create([earlier,later],options with{Detail=false}),false).Contains("Rowan"),"politics filter");
        var war=new RealmChange("warBegan","North and South went from truce to war.",14,15);
        var conflict=Create([earlier,later with{Politics=[war]}],options);
        Check(conflict.Events(1,false).Single(p=>p.Key.StartsWith("warBegan/")).Short=="War · North and South","event first");
        Check(text.Contains("Completed quest") && text.Contains("Personal town"),"complete register of first observations");
        var shortName=Create([earlier with{Info=earlier.Info with{Player="Al"}}],options with{Alias="A$1"});
        Check(shortName.Safe("Al’s allegiance in Calradia")=="A$1’s allegiance in Calradia","short names");
        var redacted=Create([earlier,later],new(Level:false,Army:false,Kingdoms:false,Holdings:false,Reputation:false,
            Milestones:false,Edition:Edition.Complete));
        var withheld=Write(redacted,false);
        Check(!new[]{"North","Rowan","treasury","level","fief","quest","experience","rank","marshal","message","morale"}
            .Any(s=>withheld.Contains(s,StringComparison.OrdinalIgnoreCase)),"category suppression");
        Check(!redacted.Comparison,"private political comparison");
        try{Create([later,earlier],options);throw new Exception("reverse order");}
        catch(InvalidDataException){tests++;}
        try{Create([earlier,later,later with{Info=later.Info with{Id=3}}],options);throw new Exception("sibling");}
        catch(InvalidDataException){tests++;}
        using(var ink=new CampaignPrint(conflict,null,default)){
            var battle=conflict.Events(1,false).Single(p=>p.Key.StartsWith("warBegan/"));
            var leaf=Create([earlier,earlier with{Info=later.Info,Politics=[war]}],options with{Level=false,Army=false}).Timeline(3).Last();
            Check(leaf.Text==battle.Short && ink.CaptionLines(leaf with{Text=new string('X',100)},300,34,true)
                .SequenceEqual(new[]{"War broke out"}),"whole diplomatic caption");
            Check(ink.CaptionLines(leaf with{Text="Completed · Collect Five Men"},295,34,true).Length==2,"mobile wrap");
        }
        using(var gallery=new CampaignPrint(book,null,default)) {
            foreach(var (format,w,h) in new[]{(Format.Landscape,1920,1080),(Format.Portrait,1080,1350),(Format.Comparison,1920,1080)}) {
                var png=gallery.Picture(format);
                Check(BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16))==w &&
                    BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20))==h,"dimensions");
            }
            Check(!gallery.Terrain && gallery.MapNote.Contains("Schematic"),"missing terrain");
        }
        using var stopped=new CancellationTokenSource();
        stopped.Cancel();
        try{using var art=new CampaignPrint(one,null,stopped.Token);CampaignBook.Compose(one,true,art,stopped.Token);throw new Exception("cancel");}
        catch(OperationCanceledException){tests++;}
        // The file-based harness does not pump Avalonia's dispatcher.
        Task.Run(async () => {
            var folder=Directory.CreateTempSubdirectory("Chronicle-export-");
            try {
                string file=Path.Combine(folder.FullName,"წიგნი.html");
                await ExportWindow.WriteNew(file,[42],default);
                try{await ExportWindow.WriteNew(file,[21],default);throw new Exception("overwrite");}
                catch(IOException){Check(File.ReadAllBytes(file).SequenceEqual(new byte[]{42}),"original");}
                try{await ExportWindow.WriteNew(file+".new",[22],stopped.Token);throw new Exception("cancelled write");}
                catch(OperationCanceledException){Check(folder.GetFiles().Length==1,"staging cleanup");}
            } finally { folder.Delete(true); }
        }).GetAwaiter().GetResult();
        var many=Enumerable.Range(1,1000).Select(Moment).ToArray();
        var watch=Stopwatch.StartNew();
        var longBook=Write(Create(many,options,false),true);
        Check(longBook.Split("<article").Length==1001,"complete edition");
        Console.WriteLine($"Synthetic 1,000 records without terrain, HTML {watch.ElapsedMilliseconds} ms, {longBook.Length} characters.");
        Console.WriteLine($"{tests} export checks passed");
    }
}
