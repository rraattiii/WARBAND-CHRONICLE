using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using static WarbandChronicle.Ink;

namespace WarbandChronicle;

sealed partial class JournalWindow : Window
{
    readonly string? profile;
    readonly Grid layout = Ink.Grid();
    readonly Grid frame = Ink.Grid(rows: "82,*,52");
    readonly Grid pages = Ink.Grid("32*,68*");
    readonly Grid left = Ink.Grid(rows: "Auto,Auto,*,Auto");
    readonly Grid right = Ink.Grid(rows: "*,Auto");
    readonly ScrollViewer article = Scroll(new StackPanel());
    readonly StackPanel nav = new() { Orientation = Orientation.Horizontal, Spacing = 30, HorizontalAlignment = HorizontalAlignment.Right };
    readonly Grid steps = Ink.Grid("*,Auto,*");
    TextBlock player = null!, date = null!, stats = null!;
    readonly TextBlock counter = Text("", 16, Brush.Parse("#624B32"));
    readonly Button earlier, later;
    readonly Button import;
    readonly List<Button> buttons = [];
    readonly List<(Button Tab, TextBlock Label, TextBlock Star)> sections = [];
    Journal? journal;
    int index, tab;
    double titleSize = 46;

    public JournalWindow(string? profile)
    {
        this.profile = profile;
        Title = "Warband Chronicle";
        Width = 1280;
        Height = 720;
        MinWidth = 760;
        MinHeight = 470;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Brush.Parse("#241611");
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Antialias);
        layout.Place(new Image { Source = BookArt.Wood, Stretch = Stretch.Fill });
        layout.Place(frame);
        frame.Place(Header());
        var paper = new Image { Source = BookArt.Paper, Stretch = Stretch.Fill };
        Avalonia.Controls.Grid.SetColumnSpan(paper, 2);
        pages.Place(paper);
        pages.Place(left);
        pages.Place(right, 1);
        var book = new Border {
            Background = Brush.Parse("#51281D"), BorderBrush = Brush.Parse("#311C12"),
            BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(9),
            BoxShadow = BoxShadows.Parse("1 8 22 0 #E0090402"),
            Child = new Border {
                BorderBrush = Brush.Parse("#A57446"), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7), Padding = new Thickness(7),
                BoxShadow = BoxShadows.Parse("inset 0 0 5 3 #23140B"),
                Child = new Border {
                    CornerRadius = new CornerRadius(5), ClipToBounds = true, Child = pages
                }
            }
        };
        frame.Place(book, row: 1);
        frame.Place(new Border {
            VerticalAlignment = VerticalAlignment.Bottom, Height = 5, Margin = new Thickness(10, 0, 10, 5),
            BorderThickness = new Thickness(0, 2, 0, 1), BorderBrush = Brush.Parse("#BB945F"),
            Background = Brush.Parse("#69472A"), IsHitTestVisible = false
        }, row: 1);
        var footer = Ink.Grid("*,Auto");
        import = FooterLink("Import save", Import);
        footer.Place(import);
        footer.Place(FooterLink("Sources & credits", async () => await Dialogs.Credits(this)), 1);
        frame.Place(footer, row: 2);

        earlier = Step("‹ Earlier save", -1);
        later = Step("Later save ›", 1);
        later.HorizontalAlignment = HorizontalAlignment.Right;
        steps.Margin = new Thickness(0, 20, 0, 0);
        steps.Place(earlier);
        steps.Place(counter, 1);
        steps.Place(later, 2);
        right.Place(article);
        right.Place(steps, row: 1);
        Content = new Viewbox { Child = layout, Stretch = Stretch.Uniform };
        Resize(new Size(Width, Height));
        SizeChanged += (_, e) => Resize(e.NewSize);
        KeyDown += (_, e) => {
            if (journal?.Entries.Length > 0 && e.Key is Key.Left or Key.Right) {
                Select(Math.Clamp(index + (e.Key == Key.Left ? -1 : 1), 0, journal.Entries.Length - 1));
                e.Handled = true;
            }
        };
        Opened += async (_, _) => {
            if (Screens.ScreenFromWindow(this) is { } screen) {
                Width = Math.Min(Width, screen.WorkingArea.Width / screen.Scaling - 18);
                Height = Math.Min(Height, screen.WorkingArea.Height / screen.Scaling - 48);
            }
            await Load(null);
        };
    }

    void Resize(Size size)
    {
        if (size.Width <= 0 || size.Height <= 0) return;
        double scale = Math.Min(1, Math.Min(size.Width / 1080, size.Height / 600));
        layout.Width = size.Width / scale;
        layout.Height = size.Height / scale;
        frame.Width = Math.Min(1440, layout.Width * .94);
        double spread = frame.Width - 20;
        bool compact = layout.Height < 670;
        double top = compact ? 22 : 36;
        frame.RowDefinitions[0].Height = new GridLength(compact ? 66 : 82);
        frame.RowDefinitions[2].Height = new GridLength(compact ? 39 : 52);
        steps.Margin = new Thickness(0, compact ? 12 : 20, 0, 0);
        left.Margin = new Thickness(spread * .32 * .08, top, spread * .32 * .08, top - 8);
        right.Margin = new Thickness(spread * .68 * .07, top, spread * .68 * .17, top - 6);
        double sizeNow = Math.Clamp(layout.Width * .036, 35, 54);
        if (Math.Abs(sizeNow - titleSize) > .5) {
            titleSize = sizeNow;
            RenderPage();
        }
    }

    Grid Header()
    {
        var header = Ink.Grid("*,Auto");
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 13 };
        brand.Children.Add(BookArt.Crest());
        var wordmark = Text("", 25, Gold, true, 34);
        wordmark.LetterSpacing = 1.65;
        foreach (string part in new[] { "Warband", " Chronicle" }) {
            int n = part.IndexOf(part.TrimStart()[0]) + 1;
            wordmark.Inlines!.Add(new Run(part[..n]));
            wordmark.Inlines.Add(new Run(part[n..].ToUpperInvariant()) { FontSize = 20 });
        }
        brand.Children.Add(wordmark);
        header.Place(brand);
        foreach (string name in new[] { "Chronicle", "Army", "Quests" }) {
            int number = sections.Count;
            var label = Text(name);
            var button = Link(label, name, () => { tab = number; RenderPage(); });
            button.Padding = new Thickness(8, 8);
            button.BorderThickness = new Thickness(0, 0, 0, 1);
            button.VerticalAlignment = VerticalAlignment.Center;
            var star = Text("✦", 16, Brush.Parse("#EFC885"));
            star.FontFamily = new FontFamily("Segoe UI Symbol");
            star.IsHitTestVisible = false;
            star.HorizontalAlignment = HorizontalAlignment.Center;
            star.Margin = new Thickness(0, 45, 0, 0);
            var cell = Ink.Grid();
            cell.Place(button);
            cell.Place(star);
            nav.Children.Add(cell);
            sections.Add((button, label, star));
        }
        header.Place(nav, 1);
        return header;
    }

    static Button FooterLink(string name, Action click)
    {
        var label = Text(name, 13, Brush.Parse("#D8C7AC"));
        label.FontFamily = Sans;
        label.LetterSpacing = .5;
        var b = Link(label, name, click);
        b.Padding = new Thickness(0, 8);
        return b;
    }

    Button Step(string name, int direction) =>
        Link(Text(name, 17, Wine, true), name, () => Select(index + direction));

    async Task Load(string? label, long? tip = null)
    {
        frame.IsEnabled = false;
        try {
            var data = await Task.Run(() => Journal.Read(profile, label, tip));
            if (data.Entries.Length == 0 && data.Tips.Length > 1) {
                var chosen = await Dialogs.SelectTip(this, data.Tips);
                if (chosen != null) data = await Task.Run(() => Journal.Read(profile, data.Label, chosen.Id));
                else if (journal != null) return;
            }
            journal = data;
            ShowJournal();
        } catch (Exception e) {
            await Dialogs.Message(this, "Cannot open history", e.Message);
        } finally {
            frame.IsEnabled = true;
        }
    }

    async void Campaigns()
    {
        if (journal == null) return;
        var result = await Dialogs.SelectCampaign(this, journal.Campaigns);
        if (result != null) await Load(result.Campaign);
    }

    async void Timelines()
    {
        if (journal == null) return;
        var result = await Dialogs.SelectTip(this, journal.Tips);
        if (result != null) await Load(journal.Label, result.Id);
    }

    async void Import()
    {
        if (journal == null) return;
        var result = await new ImportWindow(profile, journal).ShowDialog<ImportResult?>(this);
        if (result == null) return;
        if (result.Imported) await Load(result.Campaign, result.SnapshotId);
        else await Dialogs.Message(this, "Already recorded", $"This save is already entry #{result.SnapshotId} in {result.Campaign}. The timeline is unchanged.");
    }

    void ShowJournal()
    {
        if (journal == null) return;
        left.Children.Clear();
        var list = new StackPanel();
        buttons.Clear();
        var entries = journal.Entries;
        var empty = entries.Length == 0;
        nav.IsVisible = !empty;
        steps.IsVisible = !empty;
        if (empty) {
            bool first = journal.Campaigns.Count == 0;
            bool chooseBranch = journal.Tips.Length > 1;
            left.Place(Caps("Native campaign"));
            left.Place(Text(first ? "Begin a chronicle" : "Open a chronicle", 30, strong: true), row: 1);
            var action = first ? "Import your first save" : chooseBranch ? "Choose a timeline" : "Choose a campaign";
            var open = Link(Text(action, 20, Wine, true), action, first ? Import : chooseBranch ? Timelines : Campaigns);
            left.Place(open, row: 2);
            var intro = new StackPanel();
            intro.Children.Add(Heading("Warband Chronicle", titleSize));
            intro.Children.Add(Text(first ? "Select a Native save and the game’s Modules / Native folder. Your campaign history stays on this computer." :
                "Choose a recorded journey to read its history. Each timeline follows only the saves linked to it."));
            article.Content = intro;
            return;
        }

        var heading = new StackPanel();
        var label = Ink.Grid("*,Auto");
        label.Place(Caps("Native campaign"));
        if (journal.Tips.Length > 1) label.Place(Link(Caps("Timeline ▾", Blue), "Choose timeline", Timelines), 1);
        heading.Children.Add(label);
        player = Text(entries[^1].Info.Player, 34, strong: true);
        player.MaxLines = 1;
        player.TextTrimming = TextTrimming.CharacterEllipsis;
        var choose = Link(player, "Choose campaign", Campaigns);
        choose.HorizontalAlignment = HorizontalAlignment.Stretch;
        choose.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        ToolTip.SetTip(choose, $"Choose campaign · {journal.Label}");
        heading.Children.Add(choose);
        heading.Children.Add(new Border { Height = 11 });
        heading.Children.Add(Rule());
        heading.Children.Add(new Border { Height = 1 });
        heading.Children.Add(Rule());
        left.Place(heading);
        date = Text("", 22, strong: true);
        date.Margin = new Thickness(0, 12, 0, 6);
        left.Place(date, row: 1);
        left.Place(Scroll(list), row: 2);
        stats = Text("", 17);
        stats.Margin = new Thickness(0, 10, 0, 0);
        left.Place(stats, row: 3);
        for (int n = 0; n < entries.Length; n++) {
            int item = n;
            var b = Link(new StackPanel(), entries[n].Info.CampaignTime + " " + entries[n].Heading, () => Select(item));
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            b.Padding = new Thickness(12, 12, 12, 13);
            b.BorderBrush = Hairline;
            b.BorderThickness = new Thickness(0, 1, 0, 0);
            buttons.Add(b);
            list.Children.Add(b);
        }
        list.Children.Add(Rule());
        Select(entries.Length - 1);
    }

    void Select(int selected)
    {
        if (journal == null || selected < 0 || selected >= journal.Entries.Length) return;
        index = selected;
        var s = journal.Entries[index].Info;
        player.Text = s.Player;
        date.Text = Entry.Date(s);
        stats.Text = $"Level {s.Level}   ·   {s.Experience} XP\nHealth   {s.Health:0.##} / {s.MaxHealth}";
        bool dates = journal.Entries[0].Info.CampaignDate != journal.Entries[^1].Info.CampaignDate;
        for (int i = 0; i < buttons.Count; i++) {
            var entry = journal.Entries[i];
            bool active = i == selected;
            var stack = new StackPanel { Spacing = 5 };
            stack.Children.Add(Caps((dates ? Entry.Date(entry.Info) + "   " : "") + entry.Info.CampaignTime,
                active ? Brush.Parse("#FFDDA3") : Wine, spacing: 1));
            stack.Children.Add(Text(entry.Heading, 20, active ? Brush.Parse("#FFF3DB") : Brown, true, 25));
            buttons[i].Background = active ? new LinearGradientBrush {
                StartPoint = RelativePoint.TopLeft, EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops = [new GradientStop(Color.Parse("#ED832E20"), 0),
                    new GradientStop(Color.Parse("#DA862D20"), .90), new GradientStop(Color.Parse("#B0862D20"), 1)]
            } : Brushes.Transparent;
            buttons[i].Content = stack;
        }
        var button = buttons[index];
        Dispatcher.UIThread.Post(() => button.BringIntoView(), DispatcherPriority.Loaded);
        earlier.IsEnabled = index > 0;
        later.IsEnabled = index < buttons.Count - 1;
        counter.Text = $"Save {index + 1} of {buttons.Count}";
        RenderPage();
    }

    void RenderPage()
    {
        if (journal == null || journal.Entries.Length == 0) return;
        for (int i = 0; i < sections.Count; i++) {
            var (button, text, star) = sections[i];
            star.IsVisible = i == tab;
            button.BorderBrush = i == tab ? Brush.Parse("#D7AC68") : Brushes.Transparent;
            text.Foreground = Brush.Parse(i == tab ? "#FFE5AC" : "#D9C5A9");
        }
        article.Content = Pages.Render(journal.Entries, index, tab, titleSize);
        article.ScrollToHome();
    }
}
