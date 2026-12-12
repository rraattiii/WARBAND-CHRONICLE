using Avalonia.Controls;
using Avalonia.Media;
using static WarbandChronicle.Ink;
using static WarbandChronicle.Dialogs;

namespace WarbandChronicle;

sealed partial class JournalWindow
{
    static CheckBox Tick(StackPanel body,string label,bool value) {
        var item = new CheckBox { Content = Text(label,18,Brown,true), IsChecked = value };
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
        var d = new Window();
        var p = new StackPanel { Spacing = 6 };
        Setup(d,"Settings",p,570);
        var saves = options.Saves ?? detected.Saves;
        var module = options.Module ?? detected.Module;
        var folder = options.Destination ?? local.DefaultBackups;
        int keep = options.Keep;
        p.Children.Add(Caps("Recording"));
        var record = Tick(p,"Record numbered saves while Chronicle is running",options.Recording);
        p.Children.Add(Text("Only the folder below is watched. Link a slot under Recording and review to continue a campaign. Other saves wait for you there.",17));
        void Browse(string title,string? path,Action<string> set) {
            var line = Text(path ?? "Choose a folder",16);
            p.Children.Add(Link(Text(title+"  ▾",19,Blue,true),title,async () => {
                try {
                    if (await Pick(d,title) is {} picked) {set(picked);line.Text=picked;}
                } catch {line.Text="Couldn’t open this folder.";}
            }));
            p.Children.Add(line);
        }
        Browse("Native save folder",saves,f=>saves=f);
        Browse("Native module folder",module,f=>module=f);
        var hide = Tick(p,"Close to the notification area while recording",options.Tray);
        p.Children.Add(Text("To stop completely, use Exit Warband Chronicle on the tray icon or Exit Chronicle in the menu.",17));
        var notices = Tick(p,"Show recording activity on the tray icon",options.Notifications);
        p.Children.Add(DoubleRule());
        p.Children.Add(Caps("Recovery copies"));
        var backups = Tick(p,"Keep verified copies of imported saves",options.Backups);
        Browse("Backup directory",folder,f=>folder=f);
        string Retention() => keep == 0 ? "Keep all backups" : $"Keep the latest {keep} per campaign";
        var retain = Text(Retention()+"  ▾",18,Blue,true);
        p.Children.Add(Link(retain,"Retention",async () => {
            var choice = await Dialogs.Choose("Keep how many verified copies?",new[]{"All","10","25","50"},s=>s).ShowDialog<string?>(d);
            if (choice == null) return;
            if (choice != "All" && !await Confirm(d,"Remove older unprotected copies after a new backup?","Allow automatic removal")) return;
            keep = choice=="All" ? 0 : int.Parse(choice);
            retain.Text=Retention()+"  ▾";
        }));
        p.Children.Add(DoubleRule());
        p.Children.Add(Caps("General"));
        var remember = Tick(p,"Remember the campaign, page and selected save",options.Remember);
        var plain = Tick(p,"Use a simple map without terrain",options.PlainMap);
        if (profile == null && OperatingSystem.IsWindows()) {
            p.Children.Add(ActionButton("Start with Windows…",async () => {
                try { await Startup(d); } catch { await Message(d,"Startup","Couldn’t update the startup shortcut."); }
            }));
        }
        p.Children.Add(Text("Your journal, review copies and limited error log stay on this computer. No telemetry.",17));
        p.Children.Add(Text(local.Home,16));
        p.Children.Add(ActionButton("Open local data folder",() => {
            try {Directory.CreateDirectory(local.Home);OpenDirectory(local.Home);} catch { }
        }));
        var status = Text("",17,Wine);
        p.Children.Add(status);
        p.Children.Add(ActionButton("Save settings",async () => {
            var updated = options with { Last = remember.IsChecked==true ? options.Last : null,
                LastTip = remember.IsChecked==true ? options.LastTip : null, Recording=record.IsChecked==true, Saves=saves, Module=module,
                Tray=hide.IsChecked==true, Notifications=notices.IsChecked==true, Backups=backups.IsChecked==true,
                Destination=folder, Keep=keep, Remember=remember.IsChecked==true, PlainMap=plain.IsChecked==true };
            if (updated.Recording && (saves == null || module == null || !File.Exists(Path.Join(module,"item_kinds1.txt")))) {
                status.Text="Choose the save folder and the game’s Modules / Native directory.";return;
            }
            try {
                if (updated.Backups) {
                    var shelf = new BackupShelf(local,updated);
                    shelf.CheckFolder(shelf.Folder);
                    if (!Directory.Exists(folder) && folder != local.DefaultBackups) throw new IOException();
                }
                if (damagedSettings && File.Exists(local.Settings))
                    File.Copy(local.Settings,local.Settings+"."+Guid.NewGuid().ToString("N")+".old");
                LocalFiles.Write(local.Settings,updated);
                damagedSettings=false;
                options=updated;
                paused=false;
                ReleaseAtlas();
                d.Close();
                await RestartRecording();
            } catch (Exception e) { local.Log("Settings",e); status.Text="Check the folder locations. Use a local backup directory outside the game and its saves."; }
        }));
        p.Children.Add(ActionButton("Cancel",()=>d.Close()));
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

    async void Backups()
    {
        try {
            var shelf = new BackupShelf(local,options);
            var entries = await Task.Run(()=>shelf.List());
            var d = new Window();
            var p = new StackPanel {Spacing=10};
            Setup(d,"Recovery copies",p,560);
            p.Children.Add(Text($"{JournalText.Count(entries.Length,"copy","copies")} · {entries.Sum(x=>x.Record?.Size??0)/1048576d:N1} MiB",20,Wine,true));
            p.Children.Add(Text("History alone cannot restore a save. Export a verified copy to a separate folder before moving it into a free game slot.",18));
            p.Children.Add(ActionButton("Backup settings",()=>{ d.Close(); Settings(); }));
            if (Directory.Exists(shelf.Folder)) p.Children.Add(ActionButton("Open backup folder",()=> {
                try { OpenDirectory(shelf.Folder); } catch { d.Close(); }
            }));
            foreach (var item in entries) {
                string title = item.Record is {} r ? $"{r.Campaign} · {r.Player} · {r.Day} {r.Time} · {r.Size/1048576d:N1} MiB · {item.Status}" : "Unreadable entry";
                p.Children.Add(Rule());
                p.Children.Add(Link(Text(title + (item.Protected ? " · protected" : "") + "  ›",19,Blue,true), title, () => {
                    d.Close(); ReviewCopy(shelf,item);
                }));
            }
            p.Children.Add(ActionButton("Close",()=>d.Close()));
            await d.ShowDialog(this);
        } catch (Exception e) { await Error(e); }
    }

    async void ReviewCopy(BackupShelf shelf,BackupEntry item)
    {
        try {
            var check=await Task.Run(()=>shelf.Verify(item));
            var r=check.Record;
            if (r==null || check.Status!="Verified") {
                await Message(this,"Verification",check.Status+" · Keep any surviving files for inspection."); return;
            }
            var actions = new List<string>{"Export verified copy"};
            if(check.Managed) {
                actions.Add(check.Protected ? "Unprotect" : "Protect");
                if(!check.Protected) actions.Add("Remove this copy");
            }
            var action = await Dialogs.Choose($"Verified · {r.Slot} · {r.CapturedUtc.ToLocalTime():g}",actions,x=>x).ShowDialog<string?>(this);
            if(action=="Export verified copy" && await Pick(this,"Choose a separate recovery folder") is {} folder) {
                string file=await Task.Run(()=>shelf.Export(check,folder));
                await Message(this,"Recovery copy verified","Exported " + Path.GetFileName(file) + ". Close Warband and copy this file to an unused numbered slot. Never replace a save you need.");
            } else if(action=="Remove this copy" && await Confirm(this,"Permanently remove this recovery copy?","Remove only this backup"))
                await Task.Run(()=>shelf.Remove(check));
            else if(action is "Protect" or "Unprotect") await Task.Run(()=>shelf.Protect(check,action=="Protect"));
        } catch(Exception e){ await Error(e); }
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

    void Help() => _ = Message(this,"Using the journal",
        "Choose Import Save and select a Native 1.174 slot in Documents / Mount&Blade Warband Savegames / Native. Each record is one saved moment. Choose its previous save to continue that timeline. If you reloaded, choose the earlier parent or start a separate timeline.\n\nRecording only runs while Chronicle is open. Enable it in Settings, then use Recording and review to link a slot. Backups are separate full copies. Use Backups to export a verified copy.\n\nRealm opens the Atlas. Borders are estimates between settlements. Export saves a book or picture to a local folder. To report a problem, use the project link under About and credits. Leave out private saves and logs.");
}
