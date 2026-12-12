using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using static WarbandChronicle.Ink;
using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

static class Dialogs
{
    public static void Setup(Window window, string title, Control content, double height)
    {
        window.Title = "Warband Chronicle";
        window.Width = 620;
        window.Height = height;
        window.MinWidth = 420;
        window.MinHeight = 200;
        window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        window.Opened += (_, _) => {
            if (window.Screens.ScreenFromWindow(window) is not { } screen) return;
            window.MaxHeight = Math.Max(200,screen.WorkingArea.Height / screen.Scaling - 52);
            window.MaxWidth = Math.Max(420,screen.WorkingArea.Width / screen.Scaling - 28);
        };
        window.Background = Brush.Parse("#4E2216");
        window.FontFamily = Book;
        var panel = Ink.Grid(rows: "Auto,*");
        panel.Margin = new Thickness(28, 20);
        var heading = Text(title, 32, Brown, true);
        heading.Margin = new Thickness(0, 0, 0, 12);
        panel.Place(heading);
        if (content is StackPanel list && list.Children.LastOrDefault() is StackPanel { Orientation: Orientation.Horizontal } actions) {
            list.Children.Remove(actions);
            panel.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            actions.Margin = new Thickness(0,10,0,0);
            panel.Place(actions,row:2);
        }
        content.Margin = new Thickness(0,0,18,0);
        panel.Place(Scroll(content), row: 1);
        window.Content = new Border {
            BorderBrush = Brush.Parse("#9B7A4F"), BorderThickness = new Thickness(4), Padding = new Thickness(2),
            Child = new Border {
                BorderBrush = Brush.Parse("#D3B37F"), BorderThickness = new Thickness(2),
                Background = new ImageBrush(BookArt.DialogPaper) { Stretch = Stretch.Fill }, Child = panel
            }
        };
        window.KeyDown += (_, e) => {
            if (e.Key == Avalonia.Input.Key.Escape && !e.Handled) window.Close();
        };
    }

    public static Button ActionButton(string label, Action action)
    {
        var button = MetalKey(label, action, 18);
        button.Width = Math.Clamp(48 + label.Length * 10, 162, 332);
        return button;
    }

    public static Task Message(Window owner, string title, string message)
    {
        var window = new Window();
        var items = new StackPanel { Spacing = 20 };
        items.Children.Add(Text(message, 19));
        items.Children.Add(ActionButton("Close", () => window.Close()));
        Setup(window, title, items, 250);
        return window.ShowDialog(owner);
    }

    public static Window Choose<T>(string title, IEnumerable<T> options, Func<T, string> name) where T : class
    {
        var window = new Window();
        var items = new StackPanel();
        foreach (var option in options) {
            string label = name(option);
            var b = Link(Text(label, 19, Blue, true), label, () => window.Close(option));
            b.Classes.Add("choice");
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.Padding = new Thickness(4, 12);
            items.Children.Add(Rule());
            items.Children.Add(b);
        }
        items.Children.Add(DoubleRule());
        var cancel = ActionButton("Cancel", () => window.Close());
        cancel.Margin = new Thickness(0, 14, 0, 0);
        items.Children.Add(cancel);
        Setup(window, title, items, Math.Clamp(139 + items.Children.Count * 29, 270, 480));
        return window;
    }

    public static Window CampaignPicker(List<CampaignInfo> options) =>
        Choose("Choose a campaign", options,
            c => $"{c.Campaign}    ·    {Count(c.SnapshotCount, "save")}");
    public static Task<CampaignInfo?> SelectCampaign(Window owner, List<CampaignInfo> options) =>
        CampaignPicker(options).ShowDialog<CampaignInfo?>(owner);

    public static Task<SnapshotInfo?> SelectTip(Window owner, SnapshotInfo[] tips) =>
        Choose("Choose a timeline", tips, Entry.Choice).ShowDialog<SnapshotInfo?>(owner);

    public static Task<SnapshotInfo?> SelectParent(Window owner, List<SnapshotInfo> rows) =>
        Choose("Choose the previous save", rows.AsEnumerable().Reverse(), Entry.Choice).ShowDialog<SnapshotInfo?>(owner);

    public static async Task Credits(Window owner)
    {
        var window = new Window();
        var body = new StackPanel { Spacing = 12 };
        body.Children.Add(Text("Warband Chronicle is an unofficial companion for offline use. Any custom title art belongs to its owners.", 19));
        string? version = System.Reflection.CustomAttributeExtensions.GetCustomAttribute<
            System.Reflection.AssemblyInformationalVersionAttribute>(typeof(App).Assembly)?.InformationalVersion.Split('+')[0];
        body.Children.Add(Text("Strelok  ·  Version " + version,18,Wine,true));
        body.Children.Add(Text("Project and issue tracker",19,Blue,true));
        body.Children.Add(new SelectableTextBlock { Text = "https://github.com/rraattiii/WARBAND-CHRONICLE", FontSize = 17 });
        body.Children.Add(Text("Warband Chronicle is free. Support for future projects is optional.",18));
        body.Children.Add(new SelectableTextBlock { Text = "https://www.patreon.com/cw/Strelok933", FontSize = 17 });
        foreach (var file in new[] { "SOURCES.md", "OFL.txt" }) {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", file);
            string credit = File.Exists(path) ? await File.ReadAllTextAsync(path) : $"{file} is missing.";
            body.Children.Add(Text(credit.Replace("## ", "").Replace("# ", ""), 18));
        }
        Setup(window, "Sources & credits", body, 470);
        await window.ShowDialog(owner);
    }
}

sealed class ImportWindow : Window
{
    readonly string? profile;
    readonly Journal journal;
    readonly StackPanel fields = new() { Spacing = 10 };
    readonly RadioButton create = new(), append = new(), branch = new(), restore = new();
    readonly TextBlock parentChoice = Text("Choose the previous save  ▾", 18, Blue, true);
    readonly TextBox label = new() { PlaceholderText = "Campaign name", Classes = { "parchment" } };
    readonly Task<WarbandFolders> discovery;
    readonly TextBlock fileName = Text("Choose a .sav file", 18);
    readonly TextBlock folderName = Text("Choose Modules / Native in your game folder", 18);
    readonly TextBlock status = Text("", 17, Wine);
    SnapshotInfo? parent;
    string? path, native;
    bool busy;

    public ImportWindow(string? profile, Journal journal, string? candidate = null)
    {
        this.profile = profile;
        this.journal = journal;
        var options = new LocalFiles(profile).Load(out _);
        discovery = Task.Run(() => {
            var found = WarbandFolders.Discover();
            return new WarbandFolders(options.Saves ?? found.Saves, options.Module ?? found.Module);
        });
        if (candidate != null) { path = candidate; fileName.Text = Path.GetFileName(path); }
        fields.Children.Add(Picker("Select save", fileName, PickFile));
        fields.Children.Add(Picker("Native folder", folderName, PickFolder));
        fields.Children.Add(Text("Chronicle reads a private copy. Your original save stays untouched.", 17, Blue));
        fields.Children.Add(DoubleRule());
        fields.Children.Add(Caps("Add to campaign"));
        var parentButton = Link(parentChoice, "Choose the previous save", async () => {
            var choice = await Dialogs.SelectParent(this, journal.Rows);
            if (choice == null) return;
            parent = choice;
            parentChoice.Text = Entry.Choice(choice) + "  ▾";
            status.Text = "";
        });
        parentButton.Classes.Add("choice");
        parentButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        parentButton.Padding = new Thickness(4, 3);
        parentButton.BorderBrush = Hairline;
        parentButton.BorderThickness = new Thickness(0, 1, 0, 1);
        void Option(RadioButton radio, string caption)
        {
            radio.Classes.Add("destination");
            radio.Content = Text(caption, 19);
            radio.GroupName = "destination";
            radio.IsCheckedChanged += (_, _) => {
                label.IsVisible = create.IsChecked == true;
                parentButton.IsVisible = append.IsChecked == true;
                status.Text = "";
            };
            fields.Children.Add(radio);
        }
        if (journal.Label != null) {
            Option(append, $"Continue “{journal.Label}”");
            Option(branch, "Start a new timeline in this campaign");
            Option(restore, "Restore missing details from the original save");
        }
        Option(create, "Add a new campaign");
        fields.Children.Add(parentButton);
        fields.Children.Add(label);
        (journal.Label == null ? create : append).IsChecked = true;
        fields.Children.Add(status);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        actions.Children.Add(Dialogs.ActionButton("Import Save", Submit));
        actions.Children.Add(Dialogs.ActionButton("Cancel", () => Close()));
        fields.Children.Add(actions);
        Dialogs.Setup(this, "Import a Native save", fields, journal.Label == null ? 552 : 598);
        if (journal.Campaigns.Count == 0) label.Text = "My campaign";
        Opened += async (_, _) => {
            var folders = await discovery;
            if (path == null && folders.Saves != null)
                fileName.Text = "Native save folder found. Choose a save.";
            if (native == null && folders.Module != null)
                SetModule(folders.Module, detected: true);
            await Preview();
        };
        Closing += (_, e) => e.Cancel = busy;
    }

    static Control Picker(string name, TextBlock value, Action click)
    {
        var grid = Ink.Grid("168,*");
        grid.Place(Dialogs.ActionButton(name, click));
        value.Margin = new Thickness(9, 0);
        grid.Place(value, 1);
        return grid;
    }

    void SetModule(string directory, bool detected)
    {
        native = directory;
        folderName.Text = detected ? "Native game files found" : directory;
        ToolTip.SetTip(folderName, directory);
    }

    async Task<IStorageFolder?> StartingFolder(string? directory)
    {
        if (directory == null) return null;
        try { return await StorageProvider.TryGetFolderFromPathAsync(directory); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
            return null;
        }
    }

    async void PickFile()
    {
        try {
            using var start = await StartingFolder(path == null ? (await discovery).Saves : Path.GetDirectoryName(path));
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions {
                Title = "Select a Native save", AllowMultiple = false, SuggestedStartLocation = start,
                FileTypeFilter = [new FilePickerFileType("Warband save") { Patterns = ["*.sav"] }]
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is string file) {
                path = file;
                fileName.Text = Path.GetFileName(path);
                await Preview();
            }
        } catch (Exception) { status.Text = "Couldn’t open the save picker. Try again."; }
    }

    async void PickFolder()
    {
        try {
            using var start = await StartingFolder(native);
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions {
                Title = "Choose the game’s Modules / Native folder", AllowMultiple = false, SuggestedStartLocation = start
            });
            if (folders.FirstOrDefault()?.TryGetLocalPath() is string dir) {
                SetModule(dir, detected: false);
                await Preview();
            }
        } catch (Exception) { status.Text = "Couldn’t open the folder picker. Try again."; }
    }

    async Task Preview()
    {
        string? source = path, module = native;
        if (source == null || module == null) return;
        try {
            var parsed = await Task.Run(() => SaveParser.Read(source,module));
            if (source == path && !busy)
                fileName.Text = $"{parsed.Player} · {parsed.Native!.CampaignDate} {parsed.Native.CampaignTime} · Native";
        } catch (Exception e) { if (!busy) status.Text = PlayerMessages.Import(e); }
    }

    async void Submit()
    {
        if (busy) return;
        if (path == null || native == null) {
            status.Text = path == null ? "Choose a save first." : "Choose the game’s Modules / Native folder.";
            return;
        }
        bool newCampaign = create.IsChecked == true, continuing = append.IsChecked == true;
        bool reprocess = restore.IsChecked == true;
        if (continuing && parent == null) {
            status.Text = "Choose the save you continued from, or start a new timeline.";
            return;
        }
        string campaign = newCampaign ? label.Text?.Trim() ?? "" : journal.Label!;
        if (campaign.Length == 0) { status.Text = "Give this campaign a name."; return; }
        long? parentId = continuing ? parent!.Id : null;
        busy = true;
        fields.IsEnabled = false;
        status.Text = "Reading save…";
        try {
            var local = new LocalFiles(profile);
            var prefs = local.Load(out _);
            bool backupFailed = false;
            var result = await Task.Run(async () => {
                using var captured = await Capture.Take(local,path,native,CancellationToken.None);
                using var db = new HistoryStore(profile);
                var added = db.Import(campaign,captured.Save,captured.Hash,parentId,!newCampaign && parentId == null && !reprocess,newCampaign,reprocess);
                if (prefs.Backups) {
                    try {
                        new BackupShelf(local,prefs).CheckFolder(new BackupShelf(local,prefs).Folder,Path.GetDirectoryName(path));
                        var info = db.Get(added.SnapshotId).Info;
                        BackupShelf.Archive(local,prefs,captured,info,db.Campaigns().Single(c => c.Campaign == campaign).Id,
                            Path.GetFileName(path),CampaignHistory.Lineage(db.Snapshots(campaign),info.Id)[0]);
                    } catch (Exception e) { backupFailed = true; local.Log("Backup",e); }
                }
                if (!backupFailed && local.Pending().Contains(path) && LocalFiles.Hash(path) == captured.Hash &&
                    Path.GetFileNameWithoutExtension(path)[5..] == captured.Hash) File.Delete(path);
                return added;
            });
            if (backupFailed) await Dialogs.Message(this,"Backup unavailable",
                "Your history is recorded. The recovery copy could not be verified. Check the backup folder and import this save again.");
            busy = false;
            Close(result);
        } catch (Exception e) {
            new LocalFiles(profile).Log("Import",e);
            status.Text = PlayerMessages.Import(e);
        } finally {
            busy = false;
            fields.IsEnabled = true;
        }
    }
}
