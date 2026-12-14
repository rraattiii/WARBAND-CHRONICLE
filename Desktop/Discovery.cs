using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using static WarbandChronicle.Dialogs;
using static WarbandChronicle.Ink;
using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

// Keep only the facts needed to recognize a save. Import checks the selected bytes again.
sealed record SaveChoice(string File,string Module,string Hash,string Player,int Level,string Date,string Time,
    long Party,long Gold,ulong Ticks,DateTime Written)
{
    public string When => JournalText.Date(Date)+" at "+Time;
    public string Summary => $"Level {Level}   ·   {When}\n{Count(Party,"member")}   ·   {Coins(Gold)}";
    public string Slot => LocalFiles.Slot(Path.GetFileName(File)) ? Path.GetFileName(File)
        : Path.GetFileName(File).Equals("last_savegame_backup.sav",StringComparison.OrdinalIgnoreCase)
            ? "Warband’s automatic backup" : "Selected save";

    public static SaveChoice Read(string file,string module)
    {
        if(!LocalFiles.Local(file) || !LocalFiles.Local(module))throw new IOException("Local files only.");
        var stamp=Capture.Stamp(file);
        var save=SaveParser.Read(file,module,out var hash);
        if(stamp!=Capture.Stamp(file))throw new IOException("Save changed during capture.");
        var native=save.Native!;
        return new(file,module,hash,save.Player,save.Level,native.CampaignDate,native.CampaignTime,
            native.MemberCount,native.Gold,save.RawGameTime,new DateTime(stamp.Stamp,DateTimeKind.Utc).ToLocalTime());
    }

    public static string[] Slots(IEnumerable<string> folders) =>
        folders.Where(Directory.Exists).SelectMany(f=>Directory.EnumerateFiles(f,"*.sav"))
            .Where(p=>LocalFiles.Slot(Path.GetFileName(p)) ||
                Path.GetFileName(p).Equals("last_savegame_backup.sav",StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(System.IO.File.GetLastWriteTimeUtc).ToArray();

    public bool Regular=>LocalFiles.Slot(Path.GetFileName(File));
    internal static SaveChoice? LastWritten(IEnumerable<SaveChoice> all) {
        var sorted=all.Where(x=>x.Regular).OrderByDescending(x=>x.Written).Take(2).ToArray();
        return sorted.Length==0 || sorted.Length==2 && sorted[0].Written==sorted[1].Written ? null : sorted[0];
    }
    public Control Description(bool includeSlot,bool latest=false)
    {
        var lines=new StackPanel();
        lines.Children.Add(Text(Player,24,Wine,true));
        if(includeSlot)lines.Children.Add(Text(Regular ? latest?"Most recently written regular save":"Regular save":Slot,18,latest?Wine:Blue,true));
        var stats=Text($"Level {Level}   ·   Party of {Party}   ·   {Coins(Gold)}\n{When}",18);
        stats.FontFeatures=Figures;
        lines.Children.Add(stats);
        if(includeSlot) {
            var stamp=Text((Regular?Slot+"   ·   ":"")+$"File written {Written:g}",17,Blue);
            stamp.FontFeatures=Figures;
            lines.Children.Add(stamp);
        }
        return lines;
    }
}

sealed class DiscoveryWindow : Window
{
    readonly StackPanel list=new(){Spacing=7};
    readonly TextBlock status=Text("",18,Wine,true);
    readonly Preferences options;
    readonly StackPanel tools=new(){Spacing=6,IsVisible=false},actions=new(){Spacing=6};
    readonly string? candidate;
    readonly bool regularOnly;
    readonly Button more;
    string? module,file;
    string[] directories=[],modules=[];
    bool closed,reading;
    public bool ExampleRequested {get;private set;}
    public bool BackupsRequested {get;private set;}

    public DiscoveryWindow(Preferences options,string? candidate=null,bool regularOnly=false)
    {
        this.options=options;
        this.regularOnly=regularOnly;
        file=this.candidate=candidate;
        var missing=candidate==null?"Can’t find your save?":"Game folder and help";
        more=Link(Text(missing+"  ›",18,Blue,true),missing,()=>{
            tools.IsVisible=!tools.IsVisible;
            if(tools.IsVisible){Height=655;Avalonia.Threading.Dispatcher.UIThread.Post(()=>tools.BringIntoView());}
        });
        if(candidate==null){
            tools.Children.Add(Actions(ActionButton("Choose a save",Manual),ActionButton("Choose save folder",()=>Pick(false))));
            tools.Children.Add(Text("Usually in Documents → Mount&Blade Warband Savegames → Native.",17));
        }
        tools.Children.Add(Actions(ActionButton("Find Warband",()=>Pick(true)),Guide.LinkTo(this,Topic.Finding,"Finding saves")));
        tools.Children.Add(Text("Choose the Warband installation or its Modules → Native folder.",17));
        var panel=new StackPanel{Spacing=7};
        panel.Children.Add(status);panel.Children.Add(tools);panel.Children.Add(list);
        actions.Children.Add(Actions(more,ActionButton("Cancel",()=>Close())));
        Setup(this,regularOnly?"Choose a regular save":candidate==null?"Find my saves":"Review a save",panel,650,actions);
        Closed+=(_,_)=>closed=true;
        Opened+=async (_,_)=>await Begin();
    }
    internal enum Issue { None, Installation, Folder, Unreadable, Unsupported, Busy }
    void Footer(Issue issue=Issue.None) {
        tools.IsVisible=false;
        if(more.Parent is Panel old)old.Children.Remove(more);
        actions.Children.Clear();
        if(issue!=Issue.None) {
            var row=Actions();
            if(issue==Issue.Installation)row.Children.Add(Primary("Choose installation folder",()=>Pick(true)));
            else if(issue==Issue.Folder)row.Children.Add(Primary("Choose save folder",()=>Pick(false)));
            else if(issue==Issue.Busy || candidate!=null)row.Children.Add(Primary("Try again",()=>{if(!reading)_=RefreshList();}));
            else row.Children.Add(Primary("Choose another save",Manual));
            if(candidate==null && issue is Issue.Busy or Issue.Folder)
                row.Children.Add(Link(Text("Choose a save",18,Blue,true),"Choose a save",Manual));
            row.Children.Add(ActionButton("Close",()=>Close()));
            actions.Children.Add(row);
            var links=Actions(more);
            if(issue==Issue.Unsupported)links.Children.Add(Guide.LinkTo(this,Topic.Trouble,"Supported versions"));
            else if(candidate==null && !regularOnly)links.Children.Add(Link(Text("Explore example  ›",18,Blue,true),"Explore example",()=>{ExampleRequested=true;Close();}));
            if(!regularOnly && issue is Issue.Unreadable or Issue.Busy)
                links.Children.Add(Link(Text("View backups  ›",18,Blue,true),"View backups",()=>{BackupsRequested=true;Close();}));
            actions.Children.Add(links);
        } else actions.Children.Add(Actions(more,ActionButton("Cancel",()=>Close())));
    }
    internal async Task Begin(Installations? found=null)
    {
        try {
            Lock(true);status.Text="Looking for Warband and your saves…";
            found??=await Task.Run(WarbandFolders.Search);
            if(closed)return;
            directories=options.Saves is string chosen && Directory.Exists(chosen)?[chosen]:found.Saves;
            modules=found.Modules;
            module=options.Module is string dir && WarbandFolders.Supported(dir)?dir:found.Defaults.Module;
            await Scan();
        } catch(Exception e){Failed(e);}
        finally {Lock(false);}
    }
    void Lock(bool busy) {
        reading=busy;
        more.IsEnabled=tools.IsEnabled=!busy;
    }
    void Failed(Exception e) {
        if(!closed){status.Text=PlayerMessages.Import(e);Height=330;Footer(module==null?Issue.Installation:Issue.Unreadable);}
    }
    async Task Scan()
    {
        if(closed)return;
        list.Children.Clear();
        Footer();
        Height=650;
        if(module==null) {
            Height=modules.Length==0?310:520;
            Footer(Issue.Installation);
            status.Text=modules.Length>1?"Choose the Warband installation you play.":
                "Chronicle couldn’t find Warband. Choose the folder where you installed the game.";
            foreach(var dir in modules) {
                var option=Link(Text(dir,18,Blue,true),"Use "+dir,async ()=>{
                    if(reading)return;
                    module=dir;
                    await RefreshList();
                });
                list.Children.Add(option);
            }
            return;
        }
        status.Text="Reading the saves on this computer…";
        string[] files=file==null ? await Task.Run(()=>SaveChoice.Slots(directories)) : [file];
        if(closed)return;
        if(files.Length==0) {
            Height=316;Footer(Issue.Folder);
            status.Text="No Warband saves found";
            list.Children.Add(Text("Save a Native campaign in Warband at least once, or choose a save on this computer.",19));
            return;
        }
        var choices=new List<SaveChoice>();
        var errors=new List<string>();
        var issue=Issue.Unreadable;
        foreach(string source in files) {
            if(closed)return;
            if(regularOnly && !LocalFiles.Slot(Path.GetFileName(source)))continue;
            try {choices.Add(await Task.Run(()=>SaveChoice.Read(source,module)));}
            catch(Exception e) {
                if(e is IOException && (e.HResult & 0xffff) is 32 or 33)issue=Issue.Busy;
                else if(issue!=Issue.Busy && PlayerMessages.Unsupported(e))issue=Issue.Unsupported;
                var name=Path.GetFileName(source);
                string label=LocalFiles.Slot(name)?name:candidate!=null?"Waiting save":
                    name.Equals("last_savegame_backup.sav",StringComparison.OrdinalIgnoreCase)?"Warband’s automatic backup":"Selected save";
                errors.Add(label+"   ·   "+PlayerMessages.Import(e));
            }
        }
        if(closed)return;
        Display(choices,errors,issue);
    }
    internal void Display(List<SaveChoice> choices,List<string> errors,Issue issue)
    {
        var newest=candidate==null && file==null?SaveChoice.LastWritten(choices):null;
        foreach(var record in choices.OrderByDescending(x=>x==newest)){
            var row=Ink.Grid("*,Auto");
            row.Place(record.Description(candidate==null,record==newest));
            string label=$"Select {record.Player} · {record.When} · {record.Slot}";
            var select=record==newest ? Primary("Select save",()=>Close(record)) : ActionButton("Select save",()=>Close(record));
            Avalonia.Automation.AutomationProperties.SetName(select,label);
            select.VerticalAlignment=VerticalAlignment.Center;
            row.Place(select,1);
            list.Children.Add(row);list.Children.Add(Rule());
        }
        foreach(string error in errors)list.Children.Add(Text(error,18,Wine));
        if(choices.Count==0){
            Footer(issue);Height=Math.Min(575,252+57*errors.Count);
            status.Text=errors.Count>0?"Your original saves and history are unchanged.":"Choose a numbered save such as sg01.sav.";
        } else {
            Height=Math.Min(690,(candidate==null?222:190)+choices.Count*(candidate==null?148:119)+errors.Count*60);
            status.Text=candidate!=null?"Check this waiting save before adding it.":regularOnly?"Choose the slot you play from.":"Choose the save you want to follow.";
        }
    }
    async Task RefreshList(){
        Lock(true);
        try{await Scan();}catch(Exception e){Failed(e);}finally{Lock(false);}
    }
    async void Pick(bool game)
    {
        try{
            var folders=await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions{
                Title=game?"Choose the Warband installation or Modules / Native":"Choose the Native save folder",AllowMultiple=false});
            if(folders.FirstOrDefault()?.TryGetLocalPath() is not string dir)return;
            if(!LocalFiles.Local(dir)){status.Text="Choose a folder on this computer.";return;}
            if(game){
                if(WarbandFolders.Supported(Path.Join(dir,"Modules","Native")))dir=Path.Join(dir,"Modules","Native");
                if(!WarbandFolders.Supported(dir)){status.Text="Choose the Native folder inside Warband’s Modules folder.";return;}
                module=dir;
            }else{directories=[dir];file=null;}
            await RefreshList();
        }catch(Exception e){Failed(e);}
    }
    async void Manual()
    {
        try{
            using var start=directories.FirstOrDefault() is string dir ?
                await StorageProvider.TryGetFolderFromPathAsync(new Uri(dir)) : null;
            var files=await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions{
                Title="Select a Native save",AllowMultiple=false,SuggestedStartLocation=start,
                FileTypeFilter=[new FilePickerFileType("Warband save"){Patterns=["*.sav"]}]});
            if(files.FirstOrDefault()?.TryGetLocalPath() is not string path)return;
            if(regularOnly && !LocalFiles.Slot(Path.GetFileName(path))){status.Text="Choose a numbered save.";return;}
            file=path;
            await RefreshList();
        }catch(Exception e){Failed(e);}
    }
}
