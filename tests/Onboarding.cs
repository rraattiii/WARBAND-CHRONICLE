#!/usr/bin/env dotnet
#:property PublishAot=false
#:property RuntimeIdentifier=win-x64
#:property AssemblyName=Chronicle
#:property NuGetAudit=false
#:project ../Desktop/WarbandChronicle.csproj

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using WarbandChronicle;

class OnboardingTests
{
    [STAThread]
    static void Main()
    {
        AppBuilder.Configure<App>().UseWin32().UseSkia().UseHarfBuzz().SetupWithoutStarting();
        int checks=0;
        void Check(bool value,string note) {
            if(!value)throw new Exception(note);
            checks++;
        }
        static Control Layout(Window w) {
            var content=(Control)w.Content!;
            var size=new Size(710,410);
            w.Width=size.Width;w.Height=size.Height;
            w.ApplyTemplate();
            foreach(var child in content.GetVisualDescendants().OfType<Control>().Reverse())child.InvalidateMeasure();
            content.InvalidateMeasure();w.InvalidateMeasure();
            w.Measure(size);w.Arrange(new Rect(size));
            content.Measure(size);content.Arrange(new Rect(size));content.UpdateLayout();
            return content;
        }
        static Button Find(Window w,string name) => Layout(w).GetVisualDescendants().OfType<Button>()
            .First(b=>AutomationProperties.GetName(b)==name);
        static void Click(Window w,string name)=>Find(w,name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        string profile="guide-"+Guid.NewGuid().ToString("N");
        var prefs=new LocalFiles(profile);
        var fresh=prefs.Load(out bool damaged);
        Check(!damaged && !fresh.Recording && !fresh.Backups && !fresh.Tray,"first run");
        var window=new JournalWindow(profile);
        Check(window.RecordingState()=="Automatic recording off","manual");
        Check(Find(window,"How it works").IsEnabled,"help before a save");
        var load=typeof(JournalWindow).GetField("journal",System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var show=typeof(JournalWindow).GetMethod("ShowJournal",System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        load.SetValue(window,new Journal(null,[],[],[],[]));
        show.Invoke(window,[null]);
        var welcome=Find(window,"Support my work");
        // The offscreen test window itself is hidden. Check the actual footer's visibility.
        Check(welcome.Parent is StackPanel {IsVisible:true} && welcome.IsVisible && welcome.Focusable &&
            !welcome.Classes.Contains("key") && welcome.Bounds.Width>0, "subtle keyboard-accessible welcome link");
        const string support="Support on Patreon";
        const string url="https://www.patreon.com/Strelok933";
        void CheckMenu(JournalWindow owner,string exit) {
            var menu=owner.MainMenu();
            var labels=Layout(menu).GetVisualDescendants().OfType<Button>().Select(AutomationProperties.GetName).ToList();
            Check(labels.Count(x=>x==support)==1 && labels.Contains(exit) && labels.Contains("About and credits"),
                "single support entry alongside credits and "+exit);
            menu.Close();
        }
        CheckMenu(window,"Exit Chronicle");
        var creditsTask=Dialogs.CreditsPage();
        var timeout=System.Diagnostics.Stopwatch.StartNew();
        while(!creditsTask.IsCompleted && timeout.Elapsed<TimeSpan.FromSeconds(10)) {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(1);
        }
        Check(creditsTask.IsCompleted,"credits loaded");
        var credits=creditsTask.GetAwaiter().GetResult();
        Check(Find(credits,support).IsEnabled && Layout(credits).GetVisualDescendants().OfType<TextBlock>()
            .Any(t=>t.Text?.StartsWith("I make free tools for people who still enjoy older games.")==true &&
                    t.Text.EndsWith("Everything I make will remain free.")),"credits message and link");
        credits.Close();
        foreach(bool footer in new[]{true,false}) {
            var visits=new List<Uri>();
            var pendingLaunch=new TaskCompletionSource<bool>();
            var link=CreatorSupport.Link(footer,uri=>{
                visits.Add(uri);
                return visits.Count switch {
                    1=>pendingLaunch.Task,
                    2=>Task.FromException<bool>(new InvalidOperationException()),
                    _=>Task.FromResult(true)
                };
            });
            void Activate()=>link.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(visits.Count==0,"no automatic browser activity");
            Activate();Activate();
            Check(visits.Count==1 && !link.IsEnabled,"one browser request at a time");
            pendingLaunch.SetResult(false);
            Dispatcher.UIThread.RunJobs();
            Check(link.IsEnabled && ((TextBlock)link.Content!).Text==url,"inline fallback for unavailable browser");
            Activate();
            Check(link.IsEnabled && ((TextBlock)link.Content!).Text==url,"browser failure is recoverable");
            Activate();
            Check(visits.Count==3 && visits.All(u=>u.AbsoluteUri==url) &&
                AutomationProperties.GetName(link)==(footer?"Support my work":support),"fixed destination and successful retry");
        }
        var guide=new Guide();
        Check(window.MinWidth<=735 && window.MinHeight<=375 && guide.MinWidth<=735 && guide.MinHeight<=375,
            "allow a 1150 by 710 display at 150% with taskbar and window borders");
        Check(Find(guide,"Take a quick tour").IsEnabled,"tour entry");
        Click(guide,"Browse all topics");
        Click(guide,"Finding your saves");
        Check(guide.Chapter==(int)Topic.Finding,"contents");
        Click(guide,"Next");
        Check(guide.Chapter==(int)Topic.Recording,"chapters");
        Click(guide,"Previous");
        Check(guide.Chapter==(int)Topic.Finding,"previous");
        Click(guide,"‹ Back");
        var exampleId="test-tour-"+Guid.NewGuid().ToString("N");
        Example.Create(exampleId);
        var demo=new JournalWindow(exampleId,example:true);
        var fictional=Journal.Read(exampleId);
        load.SetValue(demo,fictional);
        Check(fictional.Rows.Count==5 && fictional.Rows.All(x=>ExperienceProgress.At(x.Level,x.Experience)!=null),
            "fictional levels match experience");
        using(var store=new HistoryStore(exampleId)){
            var places=fictional.Rows.SelectMany(x=>store.SettlementsAt(x.Id)).ToArray();
            Check(places.Length==320 && places.All(x=>x.Garrison>0 && x.Prisoners==0 && x.Status!=null),
                "fictional map details");
            Check(places.All(x=>(x.Lord==0)==(x.OwnerCode=="trp_player")) &&
                fictional.Entries[1].Save.Transfers!.Single(x=>x.To=="trp_player").Name=="Oldmill Ford",
                "fictional holdings match My Fiefs");
            Check(fictional.Rows.All(x=>store.GetRealm(x.Id) is {Pairs.Length:6} realm &&
                realm.ActivePairs.Count(p=>p.Status=="Unknown")==5),"fictional diplomacy totals match the matrix");
        }
        Check(fictional.Entries[2].Save.Transfers!.Count(x=>x.Kingdom!=null)==8 &&
              fictional.Entries[2].Save.Transfers!.Count(x=>x.Holder!=null)==9 &&
              fictional.Entries[2].Summary().Contains("Lady Ellin now holds Highcross."),
              "holder change outside the political transfers");
        Check(fictional.Entries[^1].Summary()=="Longwater now belongs to the Reed Coast. Seven other settlements changed allegiance.",
              "one summary for the eight changes");
        show.Invoke(demo,[null]);
        CheckMenu(demo,"Leave example");
        Check(Find(demo,"Support my work").Parent is StackPanel {IsVisible:false},"welcome link hidden in a campaign");
        void CheckJournal(int expected) {
            // Inspect the first layout. A second pass used to mask zero-sized rows.
            var controls=Layout(demo).GetVisualDescendants().OfType<Control>().ToArray();
            var rows=controls.OfType<Button>().Where(x=>x.Classes.Contains("choice")).ToArray();
            var visible=rows.Select(b=>Array.FindIndex(fictional.Entries,e=>
                AutomationProperties.GetName(b)==$"{Entry.Date(e.Info)}  {e.Info.CampaignTime}   {e.Heading}")).ToArray();
            Check(rows.Length>=2 && rows.All(x=>x.Bounds is {Width:>0,Height:>0}) && visible[0]>=0 &&
                visible.SequenceEqual(Enumerable.Range(visible[0],visible.Length)),"visible chronological entries");
            var selected=rows.Single(b=>b.GetVisualDescendants().OfType<Image>().Any(x=>x.Bounds.Width>0));
            Check(visible[Array.IndexOf(rows,selected)]==expected &&
                controls.OfType<TextBlock>().Any(x=>x.Text==fictional.Entries[expected].Summary()) &&
                controls.OfType<TextBlock>().Any(x=>x.Text==$"Save {expected+1} of 5"),"selection, seal, story and counter");
        }
        CheckJournal(4);
        for(int i=3;i>=0;i--){Click(demo,"‹ Earlier save");CheckJournal(i);}
        for(int i=1;i<5;i++){Click(demo,"Later save ›");CheckJournal(i);}
        demo.TourPage(0);
        Click(demo,"Next");
        Click(demo,"Skip tour");
        Check(demo.TourStep==-1,"skip");
        demo.TourPage(0);
        Click(demo,"Next");Click(demo,"Restart");
        Check(demo.TourStep==0,"restart");
        demo.RaiseEvent(new KeyEventArgs{RoutedEvent=InputElement.KeyDownEvent,Key=Key.Escape});
        Check(demo.TourStep==-1,"escape");
        demo.TourPage(0);
        Click(demo,"‹ Earlier save");
        Click(demo,"Next");Click(demo,"Character");
        Click(demo,"Next");Click(demo,"Army");Click(demo,"Provisions");
        Check(demo.TourStep==2,"navigate during tour");
        demo.TourPage(5);
        Check(Find(demo,"Back to welcome").IsVisible && Find(demo,"Find my saves").IsVisible &&
              !Find(demo,"Leave example").IsVisible && !Find(demo,"Take a quick tour").IsVisible,"clear tour ending");
        Click(demo,"Keep exploring");
        Check(demo.TourStep==-1 && Find(demo,"Leave example").IsVisible,"finish into example");
        demo.Close();
        File.Delete(Path.Combine(Path.GetDirectoryName(new LocalFiles(exampleId).Home)!,"history-"+exampleId+".db"));
        foreach(var t in Enum.GetValues<Topic>().Skip(1)){
            guide.ShowPage((int)t);
            var panel=Layout(guide);
            Check(panel.GetVisualDescendants().OfType<Image>().Any(x=>x.Source!=null && x.Bounds.Width>50),"plate "+t);
            var back=Find(guide,"‹ Back");
            var pt=back.TranslatePoint(new Point(back.Bounds.Width,back.Bounds.Height),panel)!.Value;
            Check(pt.Y<=411 && pt.X<=711,"actions "+t);
        }
        guide.Close();
        Check(!Directory.Exists(prefs.Home),"guide has no settings or backups");
        var missing=new DiscoveryWindow(fresh);
        missing.Begin(new([],[])).GetAwaiter().GetResult();
        Check(Find(missing,"Choose installation folder").IsVisible,"direct installation picker");
        Click(missing,"Can’t find your save?");
        Check(Find(missing,"Find Warband").IsEnabled && Find(missing,"Choose a save").IsEnabled,"missing installation");
        const string traveller="მარია · Наталья";
        var choice=new SaveChoice("sg00.sav","Native","test",traveller,7,"1258-01-01","12:00",15,43,500,DateTime.Now);
        var newer=choice with {Written=choice.Written.AddHours(1),Ticks=1,File="sg01.sav"};
        var backup=choice with {File="last_savegame_backup.sav",Written=choice.Written.AddHours(2)};
        Check(SaveChoice.LastWritten([choice,newer,backup])==newer,"file write order independent of campaign order");
        Check(SaveChoice.LastWritten([choice,newer with {Written=choice.Written}])==null,"no recommendation on tie");
        Check(SaveChoice.LastWritten([backup])==null,"backup never a regular slot");
        var entry=new ImportWindow(profile,new Journal(null,[],[],[],[]),choice);
        Check(Layout(entry).GetVisualDescendants().OfType<TextBox>().Single().Text==traveller,"Unicode");
        Check(Find(entry,"Open this campaign").IsEnabled,"first save");
        SnapshotInfo Row(long id,long? parent,long tick)=>new(id,"Journal",parent,id.ToString(),"",tick,
            "1258-01-02","09:00",traveller,7,100,43,45,42,50,6,0,0,.8f);
        var prior=Row(1,null,600);
        var later=Row(2,1,700);
        var pending=new ImportWindow(profile,new Journal("Journal",[new(1,"Journal",2)],[prior,later],[later],[]),choice);
        pending.Choose("Journal",[prior,later]);
        Check(!Find(pending,"Open this campaign").IsEnabled,"no silent ancestry");
        Check(!Find(pending,"Open this campaign").IsVisible && Find(pending,"About timelines").IsEnabled,
            "explain the timeline choice before showing the final action");
        Click(pending,"Keep a separate timeline");
        Check(Find(pending,"Open this campaign").IsEnabled,"explicit path");
        var ambiguous=new ImportWindow(profile,new Journal(null,[new(1,"Journal",2),new(2,"Another",1)],[],[],[]),choice);
        Check(!Find(ambiguous,"Open this campaign").IsEnabled,"matching names never choose a journal");
        var older=PlayerMessages.Import(new InvalidDataException("Unsupported candidate version 1"));
        Check(older.Contains("1.174") && PlayerMessages.Import(new EndOfStreamException()).Contains("incomplete"),"distinct errors");
        Check(PlayerMessages.Import(new IOException("Save changed during capture.")).Contains("changed"),"slot replaced");
        Check(PlayerMessages.Import(new InvalidDataException("Waiting file has changed.")).Contains("waiting copy"),
            "pending integrity message");
        Console.WriteLine($"{checks} onboarding checks passed");
    }
}
