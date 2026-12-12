using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using static WarbandChronicle.Ink;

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
        window.Background = Brush.Parse("#4E2216");
        window.FontFamily = Book;
        var panel = Ink.Grid(rows: "Auto,*");
        panel.Margin = new Thickness(28, 20);
        var heading = Text(title, 32, Brown, true);
        heading.Margin = new Thickness(0, 0, 0, 12);
        panel.Place(heading);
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

    public static Button ActionButton(string label, Action action) => MetalKey(label, action, 18);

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
        var cancel = ActionButton("Return", () => window.Close());
        cancel.Margin = new Thickness(0, 14, 0, 0);
        items.Children.Add(cancel);
        Setup(window, title, items, Math.Clamp(139 + items.Children.Count * 29, 270, 480));
        return window;
    }

    public static Window CampaignPicker(List<CampaignInfo> options) =>
        Choose("Choose a campaign", options,
            c => $"{c.Campaign}    ·    {c.SnapshotCount} {(c.SnapshotCount == 1 ? "save" : "saves")}");
    public static Task<CampaignInfo?> SelectCampaign(Window owner, List<CampaignInfo> options) =>
        CampaignPicker(options).ShowDialog<CampaignInfo?>(owner);

    public static Task<SnapshotInfo?> SelectTip(Window owner, SnapshotInfo[] tips) =>
        Choose("Choose a timeline", tips, Entry.Choice).ShowDialog<SnapshotInfo?>(owner);

    public static Task<SnapshotInfo?> SelectParent(Window owner, List<SnapshotInfo> rows) =>
        Choose("Continue from a save", rows.AsEnumerable().Reverse(), Entry.Choice).ShowDialog<SnapshotInfo?>(owner);

    public static async Task Credits(Window owner)
    {
        var window = new Window();
        var body = new StackPanel { Spacing = 12 };
        body.Children.Add(Text("Warband Chronicle is an unofficial, offline companion. Optional local title artwork belongs to its respective rights holders.", 19));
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
    readonly TextBlock parentChoice = Text("Choose the preceding save  ▾", 18, Blue, true);
    readonly TextBox label = new() { PlaceholderText = "New campaign label", Classes = { "parchment" } };
    readonly Task<WarbandFolders> discovery = Task.Run(WarbandFolders.Discover);
    readonly TextBlock fileName = Text("Choose a .sav file", 18);
    readonly TextBlock folderName = Text("Choose the game’s Modules / Native folder", 18);
    readonly TextBlock status = Text("", 17, Wine);
    SnapshotInfo? parent;
    string? path, native;
    bool busy;

    public ImportWindow(string? profile, Journal journal)
    {
        this.profile = profile;
        this.journal = journal;
        fields.Children.Add(Picker("Select save", fileName, PickFile));
        fields.Children.Add(Picker("Native folder", folderName, PickFolder));
        fields.Children.Add(DoubleRule());
        fields.Children.Add(Caps("Save destination"));
        var parentButton = Link(parentChoice, "Choose the preceding save", async () => {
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
            Option(append, $"Continue campaign “{journal.Label}”");
            Option(branch, "Start a new timeline");
            Option(restore, "Restore missing details for an exact match only");
        }
        Option(create, "Begin a new campaign");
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
                fileName.Text = "Native saves found. Choose a save.";
            if (native == null && folders.Module != null)
                SetModule(folders.Module, detected: true);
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
        folderName.Text = detected ? "Native found automatically" : directory;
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
            }
        } catch (Exception e) { status.Text = e.Message; }
    }

    async void PickFolder()
    {
        try {
            using var start = await StartingFolder(native);
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions {
                Title = "Select the installed Modules / Native folder", AllowMultiple = false, SuggestedStartLocation = start
            });
            if (folders.FirstOrDefault()?.TryGetLocalPath() is string dir) {
                SetModule(dir, detected: false);
            }
        } catch (Exception e) { status.Text = e.Message; }
    }

    async void Submit()
    {
        if (busy) return;
        if (path == null || native == null) {
            status.Text = "Select a save file and its Native module folder.";
            return;
        }
        bool newCampaign = create.IsChecked == true, continuing = append.IsChecked == true;
        bool reprocess = restore.IsChecked == true;
        if (continuing && parent == null) {
            status.Text = "Choose the actual parent save, or start a separate timeline.";
            return;
        }
        string campaign = newCampaign ? label.Text?.Trim() ?? "" : journal.Label!;
        if (campaign.Length == 0) { status.Text = "Enter a campaign label."; return; }
        long? parentId = continuing ? parent!.Id : null;
        busy = true;
        fields.IsEnabled = false;
        status.Text = "Reading the save…";
        try {
            var result = await Task.Run(() => Journal.Import(profile, campaign, path, native, parentId, newCampaign, reprocess));
            busy = false;
            Close(result);
        } catch (Exception e) {
            status.Text = e is EndOfStreamException ? "The save is incomplete. Choose another file." :
                e.Message.Contains("predates") ? "This save is older than the selected parent. Choose another parent or a new timeline." : e.Message;
        } finally {
            busy = false;
            fields.IsEnabled = true;
        }
    }
}
