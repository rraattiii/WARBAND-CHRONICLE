using Avalonia.Controls;
using Avalonia.Media;
using static WarbandChronicle.Ink;
using static WarbandChronicle.Dialogs;

namespace WarbandChronicle;

sealed partial class JournalWindow
{
    static CheckBox Tick(StackPanel body,string label,bool value) {
        var item = new CheckBox { Content = Text(label,18,Brown,true), IsChecked = value };
        Avalonia.Automation.AutomationProperties.SetName(item,label);
        body.Children.Add(item);
        return item;
    }
    static async Task<bool> Confirm(Window parent,string title,string action) =>
        await Dialogs.Choose(title,new[] { action },x=>x).ShowDialog<string?>(parent) == action;

    async void Settings()
    {
        try {
            var detected = await Task.Run(WarbandFolders.Discover);
            await PreferencesDialog(detected).ShowDialog(this);
        } catch (Exception e) { await Error(e); }
    }

    Window PreferencesDialog(WarbandFolders detected)
    {
        var d=new Window{MinWidth=550};
        var body=new StackPanel{Spacing=6};
        var basic=new StackPanel{Spacing=3};
        var p=new StackPanel{Spacing=6,IsVisible=false};
        var saves=options.Saves ?? detected.Saves;
        var module=options.Module ?? detected.Module;
        var folder=options.Destination ?? local.DefaultBackups;
        int keep=options.Keep;
        var status=Text("",17,Wine);
        var record=Tick(basic,"Automatically record saves",options.Recording);
        basic.Children.Add(Text("Watch numbered saves while Chronicle runs. Review each new save unless you choose automatic continuation.",17));
        basic.Children.Add(Guide.LinkTo(d,Topic.Recording,"How recording works  ›"));
        basic.Children.Add(Rule());
        var backups=Tick(basic,"Back up my saves",options.Backups);
        basic.Children.Add(Text("Make a separate copy when you add a save to history. Waiting saves still need review.",17));
        basic.Children.Add(Guide.LinkTo(d,Topic.Backups,"How to recover a save  ›"));
        basic.Children.Add(Rule());
        var hide=Tick(basic,"Run in the background",options.Tray);
        var trayInfo=Text("",17);basic.Children.Add(trayInfo);
        bool startupAvailable=profile==null && OperatingSystem.IsWindows();
        Button startup=null!;
        startup=Link(Text("",18,Blue,true),"Start with Windows",async ()=>{
            if(!startupAvailable)return;
            try{await Startup(d);UpdateStartup();}
            catch{await Message(d,"Startup","Couldn’t update the shortcut. Check your Windows Startup folder.");}
        });
        void UpdateStartup(){
            bool enabled=startupAvailable && File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"Warband Chronicle.lnk"));
            ((TextBlock)startup!.Content!).Text="Start with Windows   ·   "+(startupAvailable?(enabled?"Shortcut present  ›":"Off  ›"):"Unavailable in a private profile");
        }
        basic.Children.Add(Rule());
        startup.IsEnabled=startupAvailable;
        UpdateStartup();
        basic.Children.Add(startup);
        basic.Children.Add(Text("Open Chronicle when you sign in. Shortcut changes take effect on confirmation.",17));
        var advanced=p;
        var paths=new StackPanel{Spacing=6};
        var limits=new StackPanel{Spacing=6,IsVisible=false};
        var other=new StackPanel{Spacing=6,IsVisible=false};
        void Switch(int n){
            paths.IsVisible=n==0;limits.IsVisible=n==1;other.IsVisible=n==2;
            advanced.Children[0]=Sections(["Recording","Backups","General"],n,Switch);
        }
        advanced.Children.Add(Sections(["Recording","Backups","General"],0,Switch));
        advanced.Children.Add(paths);advanced.Children.Add(limits);advanced.Children.Add(other);
        p=paths;
        var notices=Tick(p,"Show recording activity on the tray icon",options.Notifications);
        void UpdateTray(){
            notices.IsEnabled=hide.IsEnabled=record.IsChecked==true;
            trayInfo.Text=hide.IsEnabled?"Keep recording after closing the window. Exit Chronicle stops it.":"Requires automatic recording.";
        }
        record.IsCheckedChanged+=(_,_)=>UpdateTray();UpdateTray();
        bool configure=false;
        var change=ActionButton("Change campaign or slot",()=>{
            record.IsChecked=true;configure=true;
            status.Text="Save settings to choose a campaign or return to confirming every save.";
        });
        p.Children.Add(change);
        p.Children.Add(Text(options.Follow is {} follow ? $"Following {follow.Slot}. Change the selection to stop following it." : "New saves wait for confirmation unless you choose automatic continuation.",17));
        void Browse(string title,string? path,Action<string> set) {
            var line=Text(path??"Choose a folder",17);
            line.TextWrapping=Avalonia.Media.TextWrapping.Wrap;
            p.Children.Add(Link(Text(title+"  ▾",19,Blue,true),title,async ()=>{
                try {
                    if(await Pick(d,title) is {} picked) {
                        if(!LocalFiles.Local(picked)){status.Text="Choose a folder on this computer.";return;}
                        set(picked);line.Text=picked;status.Text="";
                    }
                }catch{status.Text="Couldn’t open the folder picker. Try again.";}
            }));
            p.Children.Add(line);
        }
        Browse("Native save folder",saves,f=>saves=f);
        Browse("Warband installation",module,f=>module=WarbandFolders.Supported(Path.Join(f,"Modules","Native"))?Path.Join(f,"Modules","Native"):f);
        p=limits;
        p.Children.Add(DoubleRule());
        Browse("Backup directory",folder,f=>folder=f);
        string Retention()=>keep==0?"Keep all backups":$"Keep the latest {keep} per campaign";
        var retain=Text(Retention()+"  ▾",18,Blue,true);
        p.Children.Add(Link(retain,"How many backups to keep",async ()=>{
            var choice=await Dialogs.Choose("Keep how many verified copies?",new[]{"All","10","25","50"},s=>s).ShowDialog<string?>(d);
            if(choice==null)return;
            if(choice!="All" && !await Confirm(d,"Remove older backups during cleanup?","Allow automatic removal"))return;
            keep=choice=="All"?0:int.Parse(choice);
            retain.Text=Retention()+"  ▾";
        }));
        p.Children.Add(Text("A limit can remove older copies after a new backup. Choose Keep during cleanup to save a copy.",17));
        p.Children.Add(Guide.LinkTo(d,Topic.Backups,"Backups and recovery  ›"));
        p.Children.Add(DoubleRule());
        p=other;
        var remember=Tick(p,"Remember the campaign, page and selected save",options.Remember);
        var plain=Tick(p,"Use a simple map without terrain",options.PlainMap);
        p.Children.Add(Text("Your journal, waiting saves and short error log stay on this computer.",17));
        p.Children.Add(Text(local.Home,16));
        p.Children.Add(ActionButton("Open local data folder",()=>{
            try{Directory.CreateDirectory(local.Home);OpenDirectory(local.Home);}
            catch{status.Text="Couldn’t open the local folder. Check your folder permissions.";}
        }));
        p.Children.Add(ActionButton("Manage campaigns",()=>{d.Close();Manage();}));
        p=advanced;
        body.Children.Add(basic);
        var toggle=Text("Advanced settings  ▾",18,Blue,true);
        void Expand(bool open){
            // Applying templates to off-screen controls delays the simple view.
            if(open && p.Parent==null)body.Children.Add(p);
            basic.IsVisible=!open;p.IsVisible=open;
            toggle.Text=open?"‹ Simple settings":"Advanced settings  ▾";
            if(body.Parent is ScrollViewer scroll)scroll.ScrollToHome();
        }
        var bottom=new StackPanel{Spacing=4};
        bottom.Children.Add(status);
        bottom.Children.Add(Link(toggle,"Advanced settings",()=>Expand(!p.IsVisible)));
        var save=Primary("Save settings",async ()=>{
            var updated=options with {Last=remember.IsChecked==true?options.Last:null,
                LastTip=remember.IsChecked==true?options.LastTip:null,Recording=record.IsChecked==true,Saves=saves,Module=module,
                CloseChosen=hide.IsChecked==true || options.CloseChosen || options.Tray,
                Tray=record.IsChecked==true && hide.IsChecked==true,Notifications=notices.IsChecked==true,Backups=backups.IsChecked==true,
                Destination=folder,Keep=keep,Remember=remember.IsChecked==true,PlainMap=plain.IsChecked==true};
            if(updated.Recording && (saves==null || !Directory.Exists(saves) || module==null || !WarbandFolders.Supported(module))){
                status.Text="Choose the Native save folder and the game’s Modules / Native folder before recording.";
                Switch(0);Expand(true);return;
            }
            try {
                if(updated.Backups){
                    var shelf=new BackupShelf(local,updated);shelf.CheckFolder(shelf.Folder);
                    if(!Directory.Exists(folder) && folder!=local.DefaultBackups)throw new IOException();
                }
                if(updated.Recording && (!options.Recording || configure || saves!=options.Saves || module!=options.Module)){
                    var plan=await SetupRecording(updated).ShowDialog<Preferences?>(d);
                    if(plan==null)return;
                    updated=plan;
                }
                if(!updated.Recording)updated=updated with{Follow=null,AutoContinue=false};
                if(damagedSettings && File.Exists(local.Settings))
                    File.Copy(local.Settings,local.Settings+"."+Guid.NewGuid().ToString("N")+".old");
                LocalFiles.Write(local.Settings,updated);
                damagedSettings=false;
                if(!options.Recording || !updated.Recording || configure)paused=false;
                options=updated;
                ReleaseAtlas();
                d.Close();
                await RestartRecording();
            }catch(Exception e){local.Log("Settings",e);status.Text="Check folder permissions. Choose a backup folder outside Warband and its saves.";}
        });
        bottom.Children.Add(Actions(save,ActionButton("Cancel",()=>d.Close())));
        void Caption(){
            var text=record.IsChecked==true && !options.Recording?"Set up recording  ›":"Save settings";
            ((TextBlock)save.Content!).Text=text;
            Avalonia.Automation.AutomationProperties.SetName(save,text);
        }
        save.Width=225;
        record.IsCheckedChanged+=(_,_)=>Caption();Caption();
        Setup(d,"Settings",body,580,bottom);
        return d;
    }

    static async Task Startup(Window parent)
    {
        // Only the standard, user-visible Startup folder, on an explicit settings action.
        if (!OperatingSystem.IsWindows()) return;
        string folder=Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        if (!Directory.Exists(folder) || Environment.ProcessPath == null) throw new DirectoryNotFoundException();
        string file=Path.Combine(folder,"Warband Chronicle.lnk");
        const string marker="Open Warband Chronicle at sign-in";
        bool prior=File.Exists(file);
        if (!await Confirm(parent,prior ? "Remove the Chronicle sign-in shortcut?" : "Open Chronicle when you sign in?",
            prior ? "Remove shortcut" : "Create my Startup shortcut")) return;
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        dynamic link = shell.CreateShortcut(file);
        if (prior) {
            if ((string)link.Description != marker) throw new IOException();
            File.Delete(file);
        } else {
            link.Description=marker;
            link.TargetPath=Environment.ProcessPath;
            link.WorkingDirectory=AppContext.BaseDirectory;
            link.Save();
        }
        await Message(parent,"Startup",prior ? "Sign-in shortcut removed." : "The shortcut is in your Windows Startup folder. Use the same setting to remove it.");
    }

    async void Manage()
    {
        try {
            using var db = new HistoryStore(profile);
            var choice = await Dialogs.Choose("Manage campaigns",db.Campaigns(),
                c=>c.Campaign+(db.Archived(c.Campaign)?" · archived":"")).ShowDialog<CampaignInfo?>(this);
            if (choice==null) return;
            var archived=db.Archived(choice.Campaign);
            var d=new Window();
            var p=new StackPanel {Spacing=12};
            var field=new TextBox {Text=choice.Campaign,MaxLength=180,Classes={"parchment"}};
            p.Children.Add(field);
            p.Children.Add(ActionButton("Rename and open",()=>d.Close("rename")));
            p.Children.Add(ActionButton(archived?"Return to journal":"Archive without deleting",()=>d.Close("archive")));
            p.Children.Add(ActionButton("Cancel",()=>d.Close()));
            Setup(d,"Manage campaign",p,340);
            var result=await d.ShowDialog<string?>(this);
            if(result==null)return;
            var label=result=="rename"?field.Text?.Trim()??"":choice.Campaign;
            bool hide=result=="archive"&&!archived;
            db.Revise(choice,label,hide);
            await Load(hide?null:label);
        } catch(Exception e){await Error(e);}
    }

    void Help() {
        if(!ReadingBook && atlas!=null)atlas.Stop();
        Guide.Open(this,!ReadingBook && atlas!=null?Topic.Atlas:Topic.Contents);
    }
}
