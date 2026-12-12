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

    async Task Reopen()
    {
        Show();
        if (suspended) { suspended = false; await Restore(); }
        WindowState = WindowState.Normal;
        Activate();
    }

    void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (draining) { e.Cancel = true; return; }
        if (!exit && options.Tray && tray != null && e.CloseReason == WindowCloseReason.WindowClosing) {
            e.Cancel = true;
            if (Content is AtlasView) BackToBook(null,false);
            ReleaseAtlas();
            SavePosition();
            // Drop the historical register and page controls while only recording.
            if (!preparing && journal != null) {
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
        if (recorder == null) {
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
        if (draining) return;
        draining = true;
        exit = true;
        SavePosition();
        try { if (recorder != null) await recorder.DisposeAsync(); }
        catch (Exception e) { local.Log("Shutdown",e); }
        recorder = null;
        Dispatcher.UIThread.Post(() => { draining = false; Close(); });
    }

    async Task RestartRecording()
    {
        if (recorder != null) { await recorder.DisposeAsync(); recorder = null; }
        tray?.Dispose(); tray = null;
        if (closed || exit || !options.Recording) return;
        try {
            var commands = new NativeMenu();
            void Item(string title,Action action) {
                var item = new NativeMenuItem(title);
                item.Click += (_,_) => action();
                commands.Items.Add(item);
            }
            Item("Open Warband Chronicle", async () => await Reopen());
            Item("Recording status", async () => { await Reopen(); RecordingMenu(); });
            Item(paused ? "Resume recording" : "Pause recording", async () => { paused = !paused; await RestartRecording(); });
            Item("Exit Warband Chronicle", () => _ = Finish());
            tray = new TrayIcon { Icon = Crest(), ToolTipText = paused ? "Chronicle · paused" : "Chronicle · recording",
                Menu = commands, IsVisible = true };
            tray.Clicked += async (_,_) => await Reopen();
            if (!paused) {
                recorder = new Recorder(profile,local,options,notice => Dispatcher.UIThread.Post(() => {
                    if (closed) return;
                    latest = notice;
                    local.Log(notice);
                    if (options.Notifications && tray != null) tray.ToolTipText = "Chronicle · " + notice;
                }));
                recorder.Start();
            }
        } catch (Exception e) {
            local.Log("Recording",e);
            recorder = null;
            tray?.Dispose(); tray = null;
            await Message(this,"Recording unavailable","Check the save and Native folders in Settings.");
        }
    }

    async void Menu()
    {
        try {
            var entries = new List<string>();
            if (journal?.Entries.Length > 0) entries.AddRange(["Campaign records","Personal note","Export"]);
            if (example) entries = ["Campaign records","Export","Help","About and credits","Exit Chronicle"];
            else entries.AddRange(["Find my saves","Explore example","Manage campaigns","Recording and review","Backups","Settings","Help","About and credits","Exit Chronicle"]);
            var choice = await Dialogs.Choose("Warband Chronicle",entries,x=>x).ShowDialog<string?>(this);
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
                case "Help": Help(); break;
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

    async void RecordingMenu()
    {
        try {
            var panel = new StackPanel { Spacing = 9 };
            var dialog = new Window();
            var pending = local.Pending().ToArray();
            panel.Children.Add(Text(recorder != null ? "Recording while Chronicle is open" : paused ? "Recording paused" : "Manual import only",22,Wine,true));
            panel.Children.Add(Text(latest,18));
            panel.Children.Add(ActionButton("Recording settings", () => {dialog.Close();Settings();}));
            if (options.Recording) panel.Children.Add(ActionButton(paused ? "Resume" : "Pause", async () => {
                dialog.Close(); paused = !paused; await RestartRecording();
            }));
            if (journal?.Label != null) panel.Children.Add(ActionButton("Reload campaign", async () => {dialog.Close();await Load(journal.Label);}));
            if (journal?.Entries.Length > 0 && options.Saves != null) {
                panel.Children.Add(Text("Link a numbered slot only if you continue this campaign from its latest save. Unlink it before reloading an earlier save. Chronicle cannot always tell which save you loaded.",17));
                panel.Children.Add(ActionButton("Link a slot to this campaign", () => { dialog.Close(); LinkSlot(); }));
            }
            panel.Children.Add(Caps($"Needs review · {pending.Length}"));
            panel.Children.Add(Text("These private copies stay here until imported. Open the correct campaign before choosing a copy. You can also start a new campaign.",17));
            foreach (var file in pending) {
                var label = Path.GetFileName(file)[..4] + "   ·   " + File.GetLastWriteTime(file).ToString("g");
                panel.Children.Add(Link(Text(label,19,Blue,true),label,() => { dialog.Close(); ImportFile(file); }));
            }
            foreach (var file in Directory.Exists(local.Home) ? Directory.EnumerateFiles(local.Home,"sg??.json") : []) {
                if (!LocalFiles.Slot(Path.GetFileNameWithoutExtension(file)+".sav")) continue;
                panel.Children.Add(ActionButton("Unlink " + Path.GetFileNameWithoutExtension(file),async () => {
                    try { File.Delete(file);dialog.Close();await RestartRecording(); } catch (Exception e) { dialog.Close();await Error(e); }
                }));
            }
            panel.Children.Add(ActionButton("Close", () => dialog.Close()));
            Setup(dialog,"Recording and review",panel,560);
            await dialog.ShowDialog(this);
        } catch (Exception e) { await Error(e); }
    }

    async void LinkSlot()
    {
        try {
            var folder = options.Saves!;
            var slots = Directory.EnumerateFiles(folder,"*.sav").Select(Path.GetFileName).OfType<string>().Where(LocalFiles.Slot).Order().ToArray();
            if (slots.Length == 0) { await Message(this,"No slots","Choose a folder with a numbered Native save."); return; }
            var selected = await Dialogs.Choose($"Continue “{journal!.Label}” from",slots,x=>x).ShowDialog<string?>(this);
            if (selected == null) return;
            using var db = new HistoryStore(profile);
            var link = db.Associate(journal.Entries[index].Info.Id,folder,selected);
            var tip = db.RecordingTip(link.Campaign,link.Key);
            if (tip?.Id != journal.Entries[index].Info.Id) {
                await Message(this,"Review needed","Select the latest record on a single timeline. Campaigns with multiple timelines or matching identities require manual review.");
                return;
            }
            LocalFiles.Write(Recorder.Mapping(local,selected),link);
            recorder?.Reconcile();
            await Message(this,"Slot linked","Later saves with matching campaign evidence can be added automatically while recording is on.");
        } catch (InvalidOperationException) { await Message(this,"Missing details","Import the original save again before linking this slot."); }
        catch (Exception e) { await Error(e); }
    }
}
