using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System.Diagnostics;
using Avalonia.Automation;
using Avalonia.Input;
using Avalonia.Interactivity;
using System.Globalization;

namespace WarbandChronicle;

static class Verify
{
    public static void Run(AtlasView w, Preview data, Relief map, string? terrain, string output, bool playback)
    {
        var host = new Window { Content = w };
        Directory.CreateDirectory(output);
        var lines = new List<string>();
        static void Check(bool ok,string description) {
            if(!ok) throw new InvalidDataException(description);
        }

        void Click(string title) {
            var button=((Control)w.Content!).GetVisualDescendants().OfType<Button>()
                .First(b=>AutomationProperties.GetName(b)==title);
            Check(button.IsEnabled,"Disabled control "+title);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        void Capture(string name,int width=1366,int height=768,double scale=1)
        {
            var c=(Control)w.Content!;
            var size=new Size(width/scale,height/scale);
            w.Width=size.Width;w.Height=size.Height;
            w.ApplyTemplate();
            for(int i=0;i<2;i++) {
                foreach(var child in c.GetVisualDescendants().OfType<Control>().Reverse()) child.InvalidateMeasure();
                c.InvalidateMeasure();
                host.Measure(size);host.Arrange(new Rect(size));host.UpdateLayout();
                c.Measure(size);c.Arrange(new Rect(size));
                if(!playback) Dispatcher.UIThread.RunJobs();
            }
            Check(w.Path.Last<0 || c.GetVisualDescendants().OfType<TextBlock>().Any(t=>t.Text==w.Current.Info.CampaignTime && t.Bounds.Width>0),name+" missing dateline");
            using var shot=new RenderTargetBitmap(new PixelSize(width,height),new Vector(96*scale,96*scale));
            shot.Render(c);
            shot.Save(Path.Combine(output,name+".png"),new PngBitmapEncoderOptions());
            Check(w.Chart.Labels.Values.All(r=>w.Chart.Labels.Values.Count(other=>other.Intersects(r))==1),"overlapping labels");
            Check(w.Rail.Labels.All(r=>r.Left>=-6 && r.Right<=w.Rail.Bounds.Width+6),"timeline overflow");
            Check(w.Rail.Labels.All(r=>w.Rail.Labels.Count(other=>other.Intersects(r))==1),"timeline collision");
            if(w.Chosen is string key && w.Chart.Visible(w.Current.Index[key]))
                Check(w.Chart.Labels.ContainsKey(key),"hidden selection "+name);
        }

        var demo=data.Demo.Sheets;
        var real=data.Real.Sheets;
        Check(real.Length>=1 && demo.Length==7,"Verification needs the populated Native review profile.");
        Timeline LongHistory(int length)
        {
            var sheets=new Sheet[length];
            int last=-1;
            for(int i=0;i<length;i++) {
                int frame=length<7 ? 0 : i*6/(length-1);
                var basis=demo[frame];
                var date=new DateTime(1257,5,3).AddHours((i/2)*12);
                var info=basis.Info with {
                    Id=i+1, ParentId=i==0 ? null : i, Campaign="Fictional timeline",
                    CampaignDate=date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),
                    CampaignTime=date.ToString("HH:mm",CultureInfo.InvariantCulture)
                };
                sheets[i]=new Sheet(info,basis.Locations,basis.Kingdoms,frame!=last ? basis.Changes : []);
                last=frame;
            }
            return new Timeline(true,sheets);
        }

        if(playback) {
            // Capture only changes of the real offscreen window. Frame time comes
            // from the dispatcher clock. Encoding is external to the prototype.
            var longPath=LongHistory(1000);
            w.Switch(true);
            Capture("Warm");
            var timer=Stopwatch.StartNew();
            int serial=0;
            void Frame() {
                var name=$"Frame-{serial++:D3}";
                lines.Add($"{timer.ElapsedMilliseconds} {name}.png {w.FrameIndex} {w.Playing}");
                Capture(name);
            }
            using var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(45));
            var pulse=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(60)};
            var seen=new HashSet<int>();
            int displayed=-1;
            long last=0;
            Queue<(int Wait,Action Do)> actions=new();
            void After(int delay,Action task)=>actions.Enqueue((delay,task));
            After(1600,()=>{w.CycleSpeed();w.Toggle();});
            After(2200,()=>w.Toggle());
            After(1400,()=>w.Jump(-1));
            After(1500,()=>w.Toggle());
            After(10400,()=>w.Rail.Seek(w.Rail.Position(3)));
            After(1650,()=>w.Chart.Magnify(2.2));
            After(1500,()=>{w.Chart.Magnify(0);w.Highlight(w.Current.Index[w.Chosen!].FactionId!.Value);});
            After(1800,()=>{w.LoadTimeline(longPath);w.Rail.Seek(w.Rail.Position(385));});
            After(1600,()=>{w.FilterChanges();w.Jump(1);});
            After(1700,()=>w.Rail.Seek(w.Rail.Position(945)));
            After(1600,()=>cancel.Cancel());
            pulse.Tick+=(_,_)=>{
                bool dirty=false;
                if(actions.TryPeek(out var step) && timer.ElapsedMilliseconds-last>=step.Wait) {
                    last=timer.ElapsedMilliseconds;
                    actions.Dequeue().Do();
                    dirty=true;
                }
                if(w.Path==data.Demo)seen.Add(w.FrameIndex);
                if(!cancel.IsCancellationRequested && (dirty || displayed!=w.FrameIndex)) {
                    displayed=w.FrameIndex;Frame();
                }
            };
            pulse.Start();
            Dispatcher.UIThread.MainLoop(cancel.Token);
            pulse.Stop();
            lines.Add($"{timer.ElapsedMilliseconds} end");
            File.WriteAllLines(Path.Combine(output,"frames.txt"),lines);
            Check(actions.Count==0 && seen.Count==7,"recording missed historical steps");
            return;
        }

        var view=(Control)w.Content!;
        var dims=new Size(1366,768);
        w.Width=dims.Width;w.Height=dims.Height;
        w.ApplyTemplate();
        using var buffer=new RenderTargetBitmap(new PixelSize(1366,768),new Vector(96,96));
        void Draw() {
            host.Measure(dims);host.Arrange(new Rect(dims));host.UpdateLayout();
            view.Measure(dims);view.Arrange(new Rect(dims));
            Dispatcher.UIThread.RunJobs();
            buffer.Render(view);
        }
        Draw();
        lines.Add($"Main to first rendered content {App.Started.Elapsed.TotalMilliseconds:F1} ms");
        lines.AddRange(App.Stats);
        var proc=Process.GetCurrentProcess();
        void Memory(string stage) {
            proc.Refresh();
            lines.Add($"{stage} working set {proc.WorkingSet64/1048576d:F1} MiB, managed {GC.GetTotalMemory(false)/1048576d:F1} MiB");
        }
        Memory("First frame");
        using(var idle=new CancellationTokenSource(2200)) {
            var now=Stopwatch.StartNew();
            var cpu=proc.TotalProcessorTime;
            Dispatcher.UIThread.MainLoop(idle.Token);
            proc.Refresh();
            lines.Add($"Idle {100*(proc.TotalProcessorTime-cpu).TotalMilliseconds/now.Elapsed.TotalMilliseconds/Environment.ProcessorCount:F2}% machine CPU over {now.Elapsed.TotalSeconds:F1}s");
        }
        w.Switch(true);
        Draw();
        void Measure(string name,int count,Action<int> work) {
            var samples=new List<double>();
            for(int i=-1;i<count;i++) {
                var watch=Stopwatch.StartNew(); work(i<0?0:i); watch.Stop();
                if(i>=0)samples.Add(watch.Elapsed.TotalMilliseconds);
            }
            samples.Sort();
            lines.Add($"{name}, n={count} median {samples[count/2]:F3} ms, p95 {samples[(int)Math.Ceiling(count*.95)-1]:F3} ms");
        }
        Measure("Switch and draw",14,i=>{w.Go(i%7);Draw();});
        Measure("Select and draw",10,i=>{w.Select(w.Current.Locations[i]);Draw();});
        Measure("Name filter",50,i=>AtlasView.Search(w.Current,i%2==0?"a":"ir"));
        Measure("Display search",6,i=>{w.Find();Draw();Click("Close search");});
        for(int j=1;j<=4;j++) {
            for(int i=0;i<7;i++){w.Go(i);Draw();}
            GC.Collect();GC.WaitForPendingFinalizers();
            Memory($"After {j} passes");
        }
        Measure("Warmed switch and draw",14,i=>{w.Go(i%7);Draw();});
        Measure("Warmed switch without drawing",14,i=>w.Go(i%7));
        Measure("Select without drawing",10,i=>w.Select(w.Current.Locations[i]));
        Measure("Search with control creation",8,i=>{w.Find();Click("Close search");});
        File.WriteAllLines(Path.Combine(output,"metrics.txt"),lines);
        lines.Clear();

        w.Switch(false);
        int passed=0;
        foreach(var page in real) {
            w.Go(Array.IndexOf(real,page));
            Check(w.Current==page,"timeline isolation");
            foreach(var s in page.Locations) {
                Check(Relief.Located(s),"coordinate absent "+s.Name);
                var p=w.Chart.Screen(s);
                Check(w.Chart.Visible(s) && w.Chart.Pick(p)?.Code==s.Code,"hit mismatch "+s.Name);
                var world=Relief.World(Relief.PointOf(s));
                Check(Math.Abs(world.X-s.X!.Value)<.0001 && Math.Abs(world.Y-s.Y!.Value)<.0001,"projection drift");
                Check(map.Aligned(s),"marker outside district "+s.Name);
                passed++;
            }
            lines.Add($"{page.Info.CampaignTime} {string.Join(", ",page.Locations.GroupBy(s=>s.Kind).Select(g=>g.Key+" "+g.Count()))}, "+
                $"{page.Kingdoms.Count(k=>k.Active==true)} active, {page.Locations.Count(s=>s.Ownership=="Noble")} noble, "+
                $"{page.Locations.Count(s=>s.Ownership=="Unassigned")} unassigned, {page.Changes.Length} transfers.");
        }
        lines.Add($"{passed} checked markers, control cells, inverse projections and hit tests.");
        Check(map.WaterClear,"wash leaked into water");
        using(var second=new Relief(terrain,real[0])) Check(map.SamePartition(second),"partition moved");
        using(var blank=new Relief(null,real[0])) {
            Check(!blank.HasTerrain && real[0].Locations.All(blank.Aligned),"missing terrain fallback");
            blank.Draw(real[0]);
        }
        using(var bad=new Relief(Path.Combine(output,"metrics.txt"),real[0])) Check(!bad.HasTerrain,"bad terrain fallback");
        lines.Add("Repeated partition, water mask, missing and malformed terrain passed.");
        int gaps=0;
        for(int y=1;y<Chart.High;y+=24) for(int x=1;x<Chart.Wide;x+=24) {
            var p=new Point(x,y);
            if(w.Current.Locations.Any(s=>((Vector)(w.Chart.Screen(s)-p)).Length<=15))continue;
            Check(w.Chart.Pick(p)==null,"empty hit");gaps++;
        }
        Check(gaps>0 && !Chart.Clicked(default,new Point(6,0),false) && !Chart.Clicked(default,default,true),"drag");
        lines.Add($"{gaps} empty points and drag threshold passed.");
        var centre=w.Current.Index[w.Chosen!];
        w.Chart.Magnify(2.25);
        Capture("05-Terrain-Zoom");
        w.Chart.Magnify(0);
        var anchor=w.Chart.Screen(centre);
        w.Chart.Magnify(3,anchor);
        Check(((Vector)(anchor-w.Chart.Screen(centre))).Length<.01,"wheel anchor");
        w.Chart.Magnify(0);
        Capture("01-Atlas-FullHD",1920,1080);
        Capture("02-Atlas-Compact",1150,710);
        Capture("03-Real-Campaign");
        int towns=w.Current.Locations.Count(s=>s.Kind=="Town" && w.Chart.Labels.ContainsKey(s.Code));
        Check(towns>=w.Current.Locations.Count(s=>s.Kind=="Town")*.8,"town label coverage "+towns);
        lines.Add($"Overview shows {towns} town names.");
        Capture("06-Settlement-Details",1600,900);
        w.Select(w.Current.Locations.First(s=>s.Kind=="Village" && s.BoundCode==centre.Code));
        Capture("07-Village-Details");
        int saved=w.FrameIndex;
        Click("Find settlement");
        var query=((Control)w.Content!).GetVisualDescendants().OfType<TextBox>().Single();
        query.Text="ar";
        Capture("08-Settlement-Search");
        Capture("Check-Search-125",1366,768,1.25);
        Capture("Check-Search-150",1150,710,1.5);
        var results=AtlasView.Search(w.Current,"AR");
        w.MoveTo(1);
        w.Choose(1);
        Check(w.FrameIndex==saved && w.Chosen==results[1].Code,"search selection");
        var realm=centre.FactionId!.Value;
        Click(w.Current.Kingdoms.Single(k=>k.Id==realm).Name);
        Check(w.FocusedKingdom==realm && w.FrameIndex==saved,"kingdom focus");
        Capture("09-Kingdom-Selection");
        Click("Clear kingdom");
        Check(w.FocusedKingdom==null,"clear focus");
        for(int i=0;i<demo.Length;i++) {
            var d=demo[i];
            var events=i==0?[]:Transfer.Between(demo[i-1].Locations,d.Locations);
            Check(events.OrderBy(t=>t.Code).SequenceEqual(d.Changes.OrderBy(t=>t.Code)),"transfer mismatch");
            Check(d.Locations.All(s=>real[0].Index[s.Code].X==s.X && real[0].Index[s.Code].Y==s.Y),"geography drift");
            lines.Add($"{d.Info.CampaignDate} {d.Changes.Count(t=>t.Kingdom!=null)} control, {d.Changes.Count(t=>t.Holder!=null)} holder. "+
                string.Join(", ",d.Changes.Where(t=>t.Kind=="Town").Select(t=>$"{t.Name} {t.Kingdom} {t.Holder}")));
        }
        Click("Example campaign");
        Check(w.FrameIndex==0 && w.Path.Synthetic,"switch to example");
        Capture("14-Example-Campaign");
        Click("Next change ›");Check(w.FrameIndex==1,"next change");
        Capture("10-Political-Transfer");
        var original=w.Chosen;
        Click("Next settlement");Check(w.Chosen!=original,"inspect next");
        Click("Previous settlement");Check(w.Chosen==original,"inspect previous");
        w.Chart.Magnify(2.25);
        Capture("04-Political-Borders");
        w.Chart.Magnify(0);
        w.Go(3);
        Check(w.Current.Changes is [{Kingdom:null,Holder:not null}] && ReferenceEquals(map.Draw(demo[2]),map.Draw(demo[3])),"holder-only wash");
        Capture("11-Holder-Only-Transfer");
        Click("‹ Previous change");Check(w.FrameIndex==2,"previous change");
        int start=w.FrameIndex;
        w.CycleSpeed();w.Toggle();w.CycleSpeed();
        Check(w.Speed==4 && w.Playing && w.FrameIndex==start,"speed during play");
        w.Toggle();w.Advance();
        Check(!w.Playing && w.FrameIndex==start,"pause");
        w.CycleSpeed();Check(w.Speed==.5 && w.FrameIndex==start,"paused speed");w.CycleSpeed();
        w.Go(6);w.Toggle();Check(w.Playing && w.FrameIndex==0,"replay");
        w.FilterChanges();w.Advance();
        w.Go(2);
        Click("Kingdom changes");
        w.Jump(1);
        Check(w.FrameIndex==4,"control filter included a holder-only change");
        Click("Holder changes");w.Jump(-1);
        Check(w.FrameIndex==3 && w.VisibleChanges.Length==1,"holder filter");
        Click("Hide changes");
        Check(w.Display==ChangeDisplay.Hidden && w.Current.Changes.Length==1,"hidden change lost");
        Click("All changes");
        w.Switch(false);
        Check(!w.ChangesOnly && !w.Playing && w.FrameIndex==0 && w.Current==real[0] && w.FocusedKingdom==null,"switch reset");
        lines.Add("Control invocation, search, holder-only wash, real/example switch, pause, replay and four speeds passed.");
        foreach(int n in new[]{0,1,2,3,7,10,30,100,300,1000,5000}) {
            var path=LongHistory(n);
            w.LoadTimeline(path);
            if(n<2) {w.Toggle();Check(!w.Playing,"short history");}
            if(n>0) {
                for(int i=0;i<n;i++)Check(w.Rail.Index(w.Rail.Position(i))==i,"inexact rail");
                w.Rail.Seek(w.Rail.Position(n/2));Check(w.FrameIndex==n/2,"long seek");
            }
            Draw();
            Check(n==0 || w.Rail.Labels.Count is >0 and <=10,"date count");
            lines.Add($"{n} records, {w.Rail.Labels.Count} visible dates.");
        }
        // Jump expectations below refer to the 1,000-record fixture.
        w.LoadTimeline(LongHistory(1000));
        w.Go(385);Capture("12-Long-Timeline",1600,900);
        w.FilterChanges();w.Jump(1);
        Check(w.FrameIndex==500 && w.Current.Changes is [{Kingdom:null}],"holder jump");
        Capture("13-Changes-Only");
        Capture("Check-Changes-150",1150,710,1.5);
        w.Go(0);w.Toggle();
        foreach(int index in w.Path.Events) {w.Advance();Check(w.FrameIndex==index,"filter missed event");}
        Check(!w.Playing && w.FrameIndex==999,"final stop");
        w.Jump(-1);Check(w.FrameIndex==833,"backward event");
        w.Go(w.FrameIndex-1);Check(w.FrameIndex==832,"single steps with filter");
        w.Go(0);w.Jump(-1);Check(w.FrameIndex==0,"opening state");
        var template=real[0].Info;
        var root=template with {Id=1,ParentId=null};
        var sibling=root with {Id=2,ParentId=1};
        var branch=root with {Id=3,ParentId=1};
        var tip=root with {Id=4,ParentId=3};
        Check(CampaignHistory.Lineage([root,sibling,branch,tip],4).SequenceEqual([1L,3L,4L]),"ancestry");
        lines.Add("Same-date and identical timestamps, branch isolation and filtered event jumps passed.");
        var unknown=centre with {OwnerName=null,Lord=null,OwnerCode=null,FactionId=null,Kingdom=null};
        var vacant=centre with {OwnerName=null,Lord=-1,OwnerCode=null};
        var player=centre with {OwnerName=null,Lord=0,OwnerCode="player"};
        Check(AtlasView.Holder(vacant)=="Unassigned" && AtlasView.Holder(unknown)=="Unknown" &&
            AtlasView.Holder(player)=="You" && Transfer.Between([unknown],[player]).Length==0 &&
            Transfer.Between([player],[vacant]).Length==1 && Transfer.Between([vacant],[player]).Length==1 &&
            Transfer.Between([centre],[centre with {Prosperity=0,Garrison=0}]).Length==0,"ownership evidence");
        var inks=new[]{0xff000000u,0xffffffffu,0xffff0000u,0xffff0001u};
        var custom=inks.Select((c,i)=>real[0].Kingdoms[0] with {Id=i,Colour=c,Name="Realm "+i}).ToArray();
        var swatches=Relief.Palette(custom);
        var renamed=Relief.Palette(custom.Reverse().Select(k=>k with {Name="Renamed"}));
        Check(swatches.Values.Distinct().Count()==inks.Length && swatches.All(k=>k.Value==renamed[k.Key]),
              "custom colour distinction and stable order");
        Check(Transfer.Between([centre],[centre with {Kingdom="Another name"}]).Length==0,"renamed kingdom");
        var crowded=real[0].Locations.Select(s=>s with {OwnerCode="example",Lord=9001,OwnerName="Lady Ash"}).ToArray();
        var all=new Sheet(template,crowded,real[0].Kingdoms,Transfer.Between(real[0].Locations,crowded));
        w.LoadTimeline(new(true,[real[0],all]));w.Go(1);
        Capture("Check-Density");
        Check(w.VisibleChanges.Length==crowded.Length && w.Chart.Labels.Count<=towns+5,"crowded holder overview");
        Click("Kingdom changes");Check(w.VisibleChanges.Length==0,"holder counted as kingdom");
        Click("Holder changes");Check(w.VisibleChanges.Length==crowded.Length,"missing holder");
        lines.Add("Custom colours, stable identities, dense overview and four history filters passed.");
        var longPlace=centre with {Name="Castle of the Northern Mountain Pass",OwnerName="Count Alaric of the Far Eastern Marches",Status="Under siege"};
        var extra=longPlace with {Code="hidden_atlas_key",OwnerCode=null,Lord=-1};
        var test=new Sheet(template,[longPlace,extra],real[0].Kingdoms,[]);
        Check(AtlasView.Search(test,"hidden_atlas_key").Length==0 && AtlasView.Search(test,"MOuntain").Length==2,"display names");
        var playerKingdom=real[0].Kingdoms[0] with {Id=99,Code=Kingdom.Supporters,Name="The Northern Marches",State=0};
        var fallen=playerKingdom with {Id=100,Code="fallen",State=1};
        var unusual=new Sheet(template,[longPlace with {FactionId=99,Kingdom=playerKingdom.Name}],[playerKingdom,fallen],[]);
        w.LoadTimeline(new(true,[unusual,new Sheet(template,[],[],[])]));
        Capture("Check-Long-Names",1150,710);
        w.Go(1);Draw();Check(w.Chosen==null && w.Current.Changes.Length==0,"missing record");
        w.Switch(false);w.Go(real.Length-1);
        foreach(var (width,height) in new[]{(1150,710),(1366,768),(1600,900),(1920,1080),(2560,1440)})
            foreach(double scale in new[]{1,1.25,1.5}) {
                string title=width==1920 && scale==1.5?"15-Scaling-150":$"Check-{width}-{scale*100}";
                Capture(title,width,height,scale);
            }
        lines.Add("Unknown, player, unassigned, simulated kingdom states, duplicate and long names, missing register, 15 render sizes passed.");
        Check(map.Cached<=Relief.MaxImages,"unbounded cache");
        File.WriteAllLines(Path.Combine(output,"checks.txt"),lines);
    }
}
