using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using System.Diagnostics;
using static WarbandChronicle.Ink;
using static WarbandChronicle.Dialogs;

namespace WarbandChronicle;

sealed partial class JournalWindow
{
    readonly LocalFiles local;
    Preferences options;
    bool damagedSettings, exit, draining, paused, suspended;
    Recorder? recorder;
    TrayIcon? tray;
    NativeMenuItem? pauseCommand;
    string latest = "No recent activity.";

    static WindowIcon Crest()
    {
        using var stream = AssetLoader.Open(new Uri("avares://WarbandChronicle/Assets/crest.ico"));
        return new WindowIcon(stream);
    }

    async Task Restore()
    {
        if (damagedSettings)
            await Message(this,"Settings unavailable","Recording and backups are off. Your settings file has been kept. Save new settings to replace it.");
        if (options.Remember && options.Last is long last) {
            try {
                using var db = new HistoryStore(profile);
                var info = db.Get(last).Info;
                var rows = db.Snapshots(info.Campaign);
                var paths = CampaignHistory.Tips(rows).Where(t => CampaignHistory.Lineage(rows,t.Id).Contains(last)).ToArray();
                var tip = paths.Length == 1 ? paths[0] : paths.FirstOrDefault(t => t.Id == options.LastTip);
                if (tip != null && !db.Archived(info.Campaign)) {
                    if (tab == 0) tab = options.Page;
                    await Load(info.Campaign,tip.Id,CampaignHistory.Lineage(rows,tip.Id).IndexOf(last));
                    return;
                }
            } catch (Exception e) { local.Log("Restore",e); }
        }
        await Load(null);
    }

    internal async void Reactivate()
    {
        if(closed || exit || draining)return;
        try {
            if(!IsVisible)await Reopen();
            else if(OwnedWindows.LastOrDefault(w=>w.IsVisible) is Window modal)modal.Activate();
            else {
                if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
                Activate();
            }
        }catch(Exception e){local.Log("Return to window",e);}
    }

    async Task Reopen()
    {
        if(exit || closed || draining)return;
        local.Log("Reopen from notification area");
        Show();
        if (suspended) { suspended = false; await Restore(); }
        WindowState = WindowState.Normal;
        Activate();
    }

    void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (draining) { e.Cancel = true; return; }
        if(!exit && options.Recording && tray!=null && e.CloseReason==WindowCloseReason.WindowClosing &&
            !options.Tray && !options.CloseChosen && !hideOnce && !paused) {
            e.Cancel=true;
            AskOnClose();
            return;
        }
        if (!exit && (options.Tray || hideOnce) && tray != null && e.CloseReason == WindowCloseReason.WindowClosing) {
            hideOnce=false;
            local.Log("Window hidden in notification area");
            e.Cancel = true;
            if (Content is AtlasView) BackToBook(null,false);
            ReleaseAtlas();
            SavePosition();
            // Drop the historical register and page controls while only recording.
            if (journal != null) {
                left.Children.Clear();
                contents = null;
                realm = null;
                journal = null;
                article.Content = null;
                suspended = true;
            }
            Hide();
            return;
        }
        if (exit || (recorder == null && recordingChanges.CurrentCount!=0)) {
            if (!exit && !damagedSettings) SavePosition();
            return;
        }
        e.Cancel = true;
        _ = Finish();
    }

    void SavePosition()
    {
        try {
            if (example || damagedSettings || journal == null || journal.Entries.Length == 0) return;
            var last = journal.Entries[atlas != null && Content == atlas ? atlas.FrameIndex : index].Info;
            var current = local.Load(out bool damaged);
            if (damaged) return;
            options = current with { Last = current.Remember ? last.Id : null, Page = tab,
                LastTip = current.Remember ? journal.Entries[^1].Info.Id : null };
            LocalFiles.Write(local.Settings,options);
        } catch (Exception e) { local.Log("Save preferences",e); }
    }

    async Task Finish()
    {
        if (draining || closed || exit) return;
        if(OwnedWindows.Any(w=>w.IsVisible)){Reactivate();return;}
        local.Log("Exit requested");
        draining = true;
        exit = true;
        SavePosition();
        await recordingChanges.WaitAsync();
        try { if (recorder != null) await recorder.DisposeAsync(); }
        catch (Exception e) { local.Log("Shutdown",e); }
        finally { recorder=null; recordingChanges.Release(); }
        Dispatcher.UIThread.Post(() => { draining = false; Close(); });
    }

    int recordingGeneration;
    readonly SemaphoreSlim recordingChanges=new(1,1);
    async Task RestartRecording()
    {
        int generation=++recordingGeneration;
        await recordingChanges.WaitAsync();
        try {
            if(!exit && !closed && generation==recordingGeneration)await ReplaceRecorder(generation);
        } finally { recordingChanges.Release(); }
    }

    async Task ReplaceRecorder(int generation)
    {
        if (recorder != null) { await recorder.DisposeAsync(); recorder = null; }
        tray?.Dispose(); tray = null; pauseCommand=null;
        latest="";
        if(generation!=recordingGeneration || closed || exit || !options.Recording){RefreshRecording();return;}
        try {
            var commands = new NativeMenu();
            void Item(string title,Action action) {
                var item = new NativeMenuItem(title);
                item.Click += (_,_) => action();
                commands.Items.Add(item);
            }
            Item("Open Warband Chronicle", async () => await Reopen());
            Item("Recording status", async () => { await Reopen(); RecordingMenu(); });
            pauseCommand=new NativeMenuItem(paused ? "Resume recording" : "Pause recording");
            pauseCommand.Click+=async (_,_)=>{
                if(!paused && RecordingState() is not ("Recording active" or "Waiting for first save"))return;
                paused=!paused;
                await RestartRecording();
            };
            commands.Items.Add(pauseCommand);
            Item("Exit Warband Chronicle", () => _ = Finish());
            tray = new TrayIcon { Icon = Crest(), ToolTipText = paused ? "Chronicle · paused" : "Chronicle · starting",
                Menu = commands, IsVisible = true };
            local.Log(paused?"Recording paused":"Starting recorder");
            tray.Clicked += async (_,_) => await Reopen();
            if (!paused) {
                recorder = new Recorder(profile,local,options,notice => Dispatcher.UIThread.Post(() => {
                    if (closed || generation!=recordingGeneration) return;
                    latest = notice;
                    RefreshRecording();
                    local.Log(notice);
                    if (tray != null) tray.ToolTipText = "Chronicle · " + (options.Notifications?notice:RecordingState());
                }));
                recorder.Start();
            }
        } catch (Exception e) {
            local.Log("Recording",e);
            recorder = null;
            tray?.Dispose(); tray = null;
            await Message(this,"Recording unavailable","Check the save and Native folders in Settings.");
        }
        RefreshRecording();
    }

    internal Window MainMenu()
    {
        var entries = new List<string>();
        if (example) entries.AddRange(["Campaign records","Export"]);
        else {
            if (journal?.Entries.Length > 0) entries.AddRange(["Campaign records","Personal note","Export"]);
            entries.AddRange(["Find my saves","Explore example","Manage campaigns","Recording and review","Backups","Settings"]);
        }
        entries.AddRange(["How it works","About and credits",CreatorSupport.Label,example ? "Leave example" : "Exit Chronicle"]);
        return Dialogs.Choose("Warband Chronicle",entries,x=>x,
            entry=>entry==CreatorSupport.Label ? CreatorSupport.Link() : null);
    }

    async void Menu()
    {
        try {
            var choice = await MainMenu().ShowDialog<string?>(this);
            switch (choice) {
                case "Campaign records": Records(); break;
                case "Personal note": Notes(); break;
                case "Export": Export(); break;
                case "Find my saves": DiscoverSaves(); break;
                case "Explore example": Explore(); break;
                case "Manage campaigns": Manage(); break;
                case "Recording and review": RecordingMenu(); break;
                case "Backups": Backups(); break;
                case "Settings": Settings(); break;
                case "Leave example": Close(); break;
                case "How it works": Help(); break;
                case "About and credits": await Credits(this); break;
                case "Exit Chronicle": await Finish(); break;
            }
        } catch (Exception e) { await Error(e); }
    }

    async Task Error(Exception e) {
        local.Log("Operation",e);
        if (!closed) await Message(this,"Couldn’t finish","Check that the folder is available, you have space and the file is not in use. Your original saves are untouched.");
    }

    static async Task<string?> Pick(Window window,string title) {
        var selected = await window.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title=title });
        return selected.FirstOrDefault()?.TryGetLocalPath();
    }

    static void OpenDirectory(string folder) {
        if (!Directory.Exists(folder) || !LocalFiles.Local(folder)) throw new DirectoryNotFoundException();
        Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
    }

    internal string RecordingState() {
        if(!options.Recording)return "Automatic recording off";
        if(paused || recorder?.Full==true)return "Recording paused";
        if(!Directory.Exists(options.Saves))return "Save folder unavailable";
        if(recorder==null || recorder.Faulted || options.Module==null || !WarbandFolders.Supported(options.Module))
            return "Recording error";
        if(!recorder.Connected)return "Starting recording";
        return recorder.HasSeenSave?"Recording active":"Waiting for first save";
    }

    void RefreshRecording(){
        if(closed || example)return;
        try {
            int count=local.Pending().Count();
            if(recordingKey!=null)recordingKey.IsVisible=!welcomeTools.IsVisible || options.Recording || count>0 || local.HasBackupErrors;
            string state=RecordingState();
            if(pauseCommand!=null){
                bool enabled=paused || state is "Recording active" or "Waiting for first save";
                pauseCommand.IsEnabled=enabled;
                pauseCommand.Header=paused?"Resume recording":enabled?"Pause recording":"Check recording status";
            }
            string detail=count==0?"":count==1?"1 save needs review":$"{count} saves need review";
            if(count==0 && local.HasBackupErrors)detail="Backup needs attention";
            recordingLabel.Text=state+(detail==""?"":"\n"+detail);
            if(recordingKey!=null)ToolTip.SetTip(recordingKey,"Recording and review   ·   "+state);
        }catch(Exception e){local.Log("Review",e);recordingLabel.Text="Check recording";}
    }

    RecordingReport ReadReport()
    {
        string[] files;
        ReviewUsage usage;
        try { files=local.Pending().ToArray(); usage=local.Usage(); }
        catch(Exception e) {
            local.Log("Read waiting files",e);
            return new([],default,Problem:"Check access to Chronicle’s local review folder. Waiting copies have been kept.");
        }
        var prefs=options;
        string? hash=recorder?.LastHash;
        string who="",details="",following="",policy="";
        if(files.Length!=0){
            string first=files[0];
            hash=Path.GetFileNameWithoutExtension(first)[5..];
            who=local.OriginalSlot(first);
            details=who+"   ·   Waiting since "+File.GetLastWriteTime(first).ToString("g");
            try {
                if(Capture.Stamp(first).Length>Capture.Limit || LocalFiles.Hash(first)!=hash)throw new InvalidDataException();
                if(prefs.Module!=null){
                    var save=SaveChoice.Read(first,prefs.Module);
                    local.CheckPending(first,save.Hash);
                    who=save.Player+"   ·   "+save.When;
                }
            } catch(Exception e){
                local.Log("Waiting file",e);
                return new(files,usage,who,details,Problem:"Couldn’t verify the waiting copy. Check file access and your Native installation.");
            }
        }
        try {
            using var db=new HistoryStore(profile);
            if(prefs.Follow is {} link){
                var campaign=db.Campaigns().FirstOrDefault(c=>c.Id==link.Campaign);
                following=(campaign?.Campaign??"Unavailable campaign")+"   ·   "+link.Slot;
                var tip=db.RecordingTip(link.Campaign,link.Key);
                if(tip!=null) {
                    var last=db.Get(tip.Value.Id).Info;
                    policy=$"Latest entry   ·   {Entry.Date(last)} at {last.CampaignTime}\n";
                }
                policy+=!prefs.AutoContinue || tip==null?"Confirm every new save.":"Later saves may continue this timeline. A reload can go undetected.";
            }
            var row=hash==null?null:db.LastRecorded(hash);
            if(row!=null){
                who=$"{row.Player}   ·   {Entry.Date(row)} at {row.CampaignTime}";
                details+=(details==""?"":"\n")+"In your history   ·   "+row.Campaign;
            }
            string protection=hash==null?"":new BackupShelf(local,prefs).ForSave(hash);
            return new(files,usage,who,details,protection,row,
                files.Length>0 && row!=null && prefs.Backups && local.BackupFailed(row.Sha256),
                Following:following,Policy:policy,Failed:row!=null && local.BackupFailed(row.Sha256));
        } catch(Exception e){
            local.Log("Recording summary",e);
            return new(files,usage,who,details,Problem:"Check access to your local history and try again.");
        }
    }

    async void RecordingMenu()
    {
        try {
            RefreshRecording();
            var report=await Task.Run(ReadReport);
            if(!closed)await RecordingDialog(report).ShowDialog(this);
        }catch(Exception e){await Error(e);}
    }

    async Task RetryBackup(string path,SnapshotInfo row)
    {
        try {
            var prefs=options;
            await Task.Run(async ()=>{
                using var copy=await Capture.Take(local,path,prefs.Module!,default);
                if(copy.Hash!=row.Sha256)throw new InvalidDataException();
                local.CheckPending(path,copy.Hash);
                using var db=new HistoryStore(profile);
                var campaign=db.Campaigns().Single(x=>x.Campaign==row.Campaign);
                BackupShelf.Archive(local,prefs,copy,row,campaign.Id,local.OriginalSlot(path),
                    CampaignHistory.Lineage(db.Snapshots(row.Campaign),row.Id)[0]);
                local.BackupOutcome(row.Sha256,false);
                if(LocalFiles.Hash(path)==copy.Hash)File.Delete(path);
            });
            RefreshRecording();
            RecordingMenu();
        }catch(Exception e){ local.Log("Retry backup",e);await Message(this,"Check your backup folder","Your history is unchanged. Open Backup settings and try again."); }
    }

    Window RecordingDialog(RecordingReport? report=null)
    {
        report??=ReadReport();
        var dialog=new Window();
        var panel=new StackPanel{Spacing=9};
        var state=RecordingState();
        var card=RecordingCard.For(report,state,recorder?.Phase,local.HasBackupErrors);
        var pending=report.Files;
        bool active=!report.Usage.Full && state is ("Recording active" or "Waiting for first save");
        bool near=report.Usage.NearLimit && !report.Usage.Full;
        bool attention=pending.Length>0 || local.HasBackupErrors || local.HasQuarantine;
        var checkedAt=DateTime.Now;
        double height=0;
        void SettingsPage(){ dialog.Close(); Settings(); }
        void Refresh(){ dialog.Close(); RecordingMenu(); }
        void Copies(){ dialog.Close(); Backups(); }
        async void History(){
            if(report.Recorded is not {} row)return;
            dialog.Close();
            try {
                var rows=await Task.Run(()=>{
                    using var db=new HistoryStore(profile);
                    return db.Snapshots(row.Campaign);
                });
                if(closed || exit)return;
                var tips=RecordingCard.ContainingTips(rows,row.Id);
                var current=journal?.Entries.LastOrDefault()?.Info.Id;
                var tip=tips.Length==1?tips[0]:tips.FirstOrDefault(t=>t.Id==current)??await SelectTip(this,tips);
                if(tip!=null)await Load(row.Campaign,tip.Id,CampaignHistory.Lineage(rows,tip.Id).IndexOf(row.Id));
            } catch(Exception e){await Error(e);}
        }
        async void Restart(){
            dialog.Close();
            paused=false;
            await RestartRecording();
            RecordingMenu();
        }
        async void Waiting(){
            try {
                var file=await WaitingDialog(pending).ShowDialog<string?>(dialog);
                if(file==null)return;
                if(file==""){ Refresh(); return; }
                dialog.Close();
                await FindSave(file);
            }
            catch(Exception e){local.Log("Waiting list",e);await Message(dialog,"List unavailable","Refresh the recording status and try again.");}
        }
        async void ChooseFolder(){
            try {
                if(await Pick(dialog,"Choose the Native save folder") is not {} folder)return;
                if(!LocalFiles.Local(folder) || !Directory.Exists(folder))throw new IOException();
                if(options.Module==null || !WarbandFolders.Supported(options.Module)){
                    await Message(dialog,"Check the installation","Choose your Warband installation in Advanced settings first.");
                    return;
                }
                var draft=options with { Saves=folder,Follow=null,AutoContinue=false };
                if(draft.Backups){
                    var shelf=new BackupShelf(local,draft);
                    shelf.CheckFolder(shelf.Folder);
                }
                if(await SetupRecording(draft).ShowDialog<Preferences?>(dialog) is not {} plan)return;
                LocalFiles.Write(local.Settings,plan);
                options=plan;
                Restart();
            }catch(Exception e){
                local.Log("Change recording folder",e);
                await Message(dialog,"Folder unavailable","Use a local save folder separate from your backups. Check folder permissions in Settings.");
            }
        }
        Action run=card.Step switch {
            RecordingStep.RetryBackup=>async ()=>{dialog.Close();await RetryBackup(pending[0],report.Recorded!);},
            RecordingStep.Review=>async ()=>{dialog.Close();await FindSave(pending[0]);},
            RecordingStep.ChooseFolder=>ChooseFolder,
            RecordingStep.Settings=>SettingsPage,
            RecordingStep.Resume=>Restart,
            RecordingStep.History=>History,
            RecordingStep.Waiting=>Waiting,
            RecordingStep.Backups=>Copies,
            _=>Refresh
        };
        Button More(string title,Action go)=>Link(Text(title+"  ›",18,Blue,true),title,go);
        if(card.Identity.Length>0)panel.Children.Add(Text(card.Identity,21,Brown,true));
        panel.Children.Add(Text(card.Explanation,19));
        if(near)panel.Children.Add(Text("The waiting list is almost full.",18,Wine,true));
        if(pending.Length>0 && card.Step!=RecordingStep.Waiting &&
            (card.Step is not (RecordingStep.Review or RecordingStep.RetryBackup) || pending.Length>1 || near))
            panel.Children.Add(More($"Review waiting copies ({pending.Length})",Waiting));
        var extra=new StackPanel{Spacing=8,IsVisible=false};
        var toggle=Text("View details  ▾",18,Blue,true);
        panel.Children.Add(Link(toggle,"View details",()=>{
            if(extra.Children.Count==0)Details();
            extra.IsVisible=!extra.IsVisible;
            toggle.Text=extra.IsVisible?"Hide details  ▴":"View details  ▾";
            dialog.Height=extra.IsVisible?620:height;
        }));
        panel.Children.Add(extra);
        var keys=Actions(Primary(card.Action,run));
        if(card.Step==RecordingStep.ChooseFolder || (card.Step==RecordingStep.Settings && state=="Recording error"))
            keys.Children.Add(More("Try again",Restart));
        string later=card.Step switch { RecordingStep.RetryBackup=>"Do it later", RecordingStep.Review=>"Later", _=>"Close" };
        keys.Children.Add(More(later,()=>dialog.Close()));
        height=(card.Identity.Length>0?316:277)+(near?32:0)+(panel.Children.Count>4?40:0);
        Setup(dialog,card.Heading,panel,height,keys);
        return dialog;

        void Details(){
            extra.Children.Add(DoubleRule());
            extra.Children.Add(Text($"{state}   ·   Checked at {checkedAt:t}",17,Brown,true));
            if(report.Details!="")extra.Children.Add(Text(report.Details,17));
            if(report.Protection!="" && card.Step!=RecordingStep.History)
                extra.Children.Add(Text(report.Protection,17,Brown,true));
            if(report.Following!="" && card.Identity!=report.Following)
                extra.Children.Add(Text(report.Following,18,Brown,true));
            if(active){
                extra.Children.Add(Text(report.Policy==""?"All numbered slots   ·   Confirm every new save":report.Policy,17));
                extra.Children.Add(Text(options.Tray?"Closing the window keeps recording beside the Windows clock. Exit Chronicle stops it.":
                    "Keep Chronicle open to record new saves.",17));
            }
            if(attention){
                if(local.HasQuarantine)extra.Children.Add(Text("A changed waiting file was kept separately in Review → Changed.",17,Wine));
                if(local.HasBackupErrors && !report.Retry)extra.Children.Add(Text("A backup needs attention. Check Backups for details.",17,Wine));
                if(pending.Length>0)extra.Children.Add(More($"Waiting copies and storage ({pending.Length})",Waiting));
            }
            if(report.Recorded!=null && card.Step!=RecordingStep.History)extra.Children.Add(More("View campaign",History));
            if(card.Step!=RecordingStep.Backups)extra.Children.Add(More("View backups",Copies));
            if(active)extra.Children.Add(More("Pause recording",async ()=>{
                dialog.Close();paused=true;await RestartRecording();
            }));
            if(active)extra.Children.Add(More("Change campaign",async ()=>{
                try {
                    var plan=await SetupRecording(options).ShowDialog<Preferences?>(dialog);
                    if(plan==null)return;
                    LocalFiles.Write(local.Settings,plan);options=plan;Restart();
                }catch(Exception e){local.Log("Change campaign",e);await Message(dialog,"Couldn’t save settings","Check your folder permissions.");}
            }));
            if(card.Step!=RecordingStep.Settings)extra.Children.Add(More("Recording settings",SettingsPage));
            if(card.Step!=RecordingStep.Refresh)extra.Children.Add(More("Refresh",Refresh));
            extra.Children.Add(Guide.LinkTo(dialog,Topic.Recording,"How recording works  ›"));
        }
    }

    Window WaitingDialog(string[] pending)
    {
        var list=new Window();
        var panel=new StackPanel{Spacing=9};
        var usage=local.Usage();
        panel.Children.Add(Text($"{JournalText.Count(usage.Count,"save")}   ·   {usage.Bytes/1048576d:N1} MiB",19,Brown,true));
        panel.Children.Add(Text("Recording pauses at 100 copies or 512 MiB. Add a save to history or move its waiting copy to a separate folder.",18));
        foreach(var file in pending){
            string title=local.OriginalSlot(file)+"   ·   "+File.GetLastWriteTime(file).ToString("g");
            panel.Children.Add(Actions(Link(Text(title+"  ›",18,Blue,true),"Review "+title,()=>list.Close(file)),Link(Text("Set aside  ›",17,Wine,true),"Set aside "+title,async ()=>{
                try {
                    if(!await Confirm(list,"Move this waiting copy to a separate folder?","Choose a folder"))return;
                    if(await Pick(list,"Choose a separate folder") is not {} dir)return;
                    await Task.Run(()=>SetAside(file,dir));
                    list.Close("");
                } catch(Exception e){local.Log("Set aside",e);await Message(list,"Copy still waiting","Choose another local folder outside the game and its saves.");}
            })));
        }
        Setup(list,"Waiting saves",panel,515,ActionButton("Back",()=>list.Close()));
        return list;
    }

    void SetAside(string file,string folder)
    {
        var shelf=new BackupShelf(local,options);
        shelf.CheckFolder(folder);
        if(!local.Pending().Contains(file))throw new IOException();
        string hash=Path.GetFileNameWithoutExtension(file)[5..];
        if(LocalFiles.Hash(file)!=hash)throw new IOException();
        string target=Path.Join(folder,"Waiting-"+Guid.NewGuid().ToString("N")+".sav");
        File.Copy(file,target,false);
        if(LocalFiles.Hash(target)!=hash || LocalFiles.Hash(file)!=hash)throw new IOException();
        File.Delete(file);
    }
}
