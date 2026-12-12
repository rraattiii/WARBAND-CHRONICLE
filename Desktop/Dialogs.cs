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
        window.Width = 590;
        window.Height = height;
        window.MinWidth = 420;
        window.MinHeight = 200;
        window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        window.Background = Brush.Parse("#F8EBD0");
        var panel = Ink.Grid(rows: "Auto,*");
        panel.Margin = new Thickness(24);
        var heading = Text(title, 30, Wine, true);
        heading.Margin = new Thickness(0, 0, 0, 12);
        panel.Place(heading);
        panel.Place(Scroll(content), row: 1);
        window.Content = panel;
        window.KeyDown += (_, e) => {
            if (e.Key == Avalonia.Input.Key.Escape && !e.Handled) window.Close();
        };
    }

    public static Button ActionButton(string label, Action action)
    {
        var button = Link(Text(label, 18, Brushes.White, true), label, action);
        button.Background = Wine;
        button.Padding = new Thickness(17, 5);
        return button;
    }

    public static Task Message(Window owner, string title, string message)
    {
        var window = new Window();
        var items = new StackPanel { Spacing = 20 };
        items.Children.Add(Text(message, 18));
        items.Children.Add(ActionButton("Close", () => window.Close()));
        Setup(window, title, items, 250);
        return window.ShowDialog(owner);
    }

    static Task<T?> Choose<T>(Window owner, string title, IEnumerable<T> options, Func<T, string> name) where T : class
    {
        var window = new Window();
        var items = new StackPanel();
        foreach (var option in options) {
            string label = name(option);
            var b = Link(Text(label, 18, Blue, true), label, () => window.Close(option));
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.Padding = new Thickness(4, 12);
            items.Children.Add(Rule());
            items.Children.Add(b);
        }
        Setup(window, title, items, Math.Clamp(136 + items.Children.Count * 29, 210, 460));
        return window.ShowDialog<T?>(owner);
    }

    public static Task<CampaignInfo?> SelectCampaign(Window owner, List<CampaignInfo> options) =>
        Choose(owner, "Choose a campaign", options,
            c => $"{c.Campaign}    ·    {c.SnapshotCount} {(c.SnapshotCount == 1 ? "save" : "saves")}");
    public static Task<SnapshotInfo?> SelectTip(Window owner, SnapshotInfo[] tips) =>
        Choose(owner, "Choose a timeline", tips, Entry.Choice);

    public static async Task Credits(Window owner)
    {
        var window = new Window();
        var body = new StackPanel { Spacing = 12 };
        foreach (var file in new[] { "SOURCES.md", "OFL.txt" }) {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", file);
            string credit = File.Exists(path) ? await File.ReadAllTextAsync(path) : $"{file} is missing.";
            body.Children.Add(Text(credit.Replace("# ", ""), 16));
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
    readonly ComboBox mode = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    readonly ComboBox parent = new() { HorizontalAlignment = HorizontalAlignment.Stretch, PlaceholderText = "Choose the actual preceding save" };
    readonly TextBox label = new() { PlaceholderText = "New campaign label" };
    readonly TextBlock fileName = Text("Choose a .sav file", 16);
    readonly TextBlock folderName = Text("Choose the game’s Modules / Native folder", 16);
    readonly TextBlock status = Text("", 16, Wine);
    string? path, native;
    bool busy;
    bool IsNew => journal.Label == null || mode.SelectedIndex == 2;
    bool Continue => !IsNew && mode.SelectedIndex == 0;

    public ImportWindow(string? profile, Journal journal)
    {
        this.profile = profile;
        this.journal = journal;
        fields.Children.Add(Picker("Select save", fileName, PickFile));
        fields.Children.Add(Picker("Native folder", folderName, PickFolder));
        fields.Children.Add(Rule());
        fields.Children.Add(Caps("Save destination"));
        mode.ItemsSource = journal.Label == null ? new[] { "New campaign" } :
            ["Continue from a save in " + journal.Label, "New timeline in " + journal.Label, "New campaign"];
        parent.ItemsSource = journal.Rows.Select(Entry.Choice).ToArray();
        mode.SelectionChanged += (_, _) => {
            label.IsVisible = IsNew;
            parent.IsVisible = Continue;
            status.Text = "";
        };
        mode.SelectedIndex = 0;
        fields.Children.Add(mode);
        fields.Children.Add(parent);
        fields.Children.Add(label);
        fields.Children.Add(status);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 22 };
        actions.Children.Add(Dialogs.ActionButton("Import save", Submit));
        actions.Children.Add(Link(Text("Cancel", 18, Wine, true), "Cancel", () => Close()));
        fields.Children.Add(actions);
        Dialogs.Setup(this, "Import a Native save", fields, 485);
        Closing += (_, e) => e.Cancel = busy;
    }

    static Control Picker(string name, TextBlock value, Action click)
    {
        var grid = Ink.Grid("135,*");
        var button = Link(Text(name, 18, Blue, true), name, click);
        button.Padding = new Thickness(0, 7);
        grid.Place(button);
        grid.Place(value, 1);
        return grid;
    }

    async void PickFile()
    {
        try {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions {
                Title = "Select a Native save", AllowMultiple = false,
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
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions {
                Title = "Select the installed Modules / Native folder", AllowMultiple = false
            });
            if (folders.FirstOrDefault()?.TryGetLocalPath() is string dir) {
                native = dir;
                folderName.Text = dir;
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
        bool create = IsNew, append = Continue;
        if (append && parent.SelectedIndex < 0) {
            status.Text = "Choose the actual parent save, or start a separate timeline.";
            return;
        }
        string campaign = create ? label.Text?.Trim() ?? "" : journal.Label!;
        if (campaign.Length == 0) { status.Text = "Enter a campaign label."; return; }
        long? parentId = append ? journal.Rows[parent.SelectedIndex].Id : null;
        busy = true;
        fields.IsEnabled = false;
        status.Text = "Reading the save…";
        try {
            var result = await Task.Run(() => Journal.Import(profile, campaign, path, native, parentId, create));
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
