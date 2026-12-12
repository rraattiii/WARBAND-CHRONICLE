using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace WarbandChronicle;

static class Ink
{
    public static readonly FontFamily Book = new("avares://WarbandChronicle/Assets#Alegreya");
    static readonly FontFamily Semibold = new("avares://WarbandChronicle/Assets#Chronicle Semibold");
    public static readonly IBrush Brown = Brush.Parse("#321E0E"), Wine = Brush.Parse("#832E20"),
        Blue = Brush.Parse("#273D52"), Gold = Brush.Parse("#F1D6A0"), Hairline = Brush.Parse("#73825628");
    public static readonly FontFeatureCollection Figures = [FontFeature.Parse("lnum"), FontFeature.Parse("tnum")];

    public static TextBlock Text(string value, double size = 20, IBrush? color = null, bool strong = false,
                                 double? height = null) => new() {
        Text = value, FontFamily = strong ? Semibold : Book, FontSize = size, Foreground = color ?? Brown,
        LineHeight = height ?? size * 1.4, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center
    };

    public static TextBlock Caps(string value, IBrush? color = null, double size = 19, double spacing = .3)
    {
        var t = Text("", size, color ?? Wine, true, size * 1.36);
        t.LetterSpacing = spacing;
        // Retain full-size capitals even on systems without an OpenType small-caps face.
        for (int i = 0; i < value.Length;) {
            bool lower = char.IsLower(value[i]);
            int end = i + 1;
            while (end < value.Length && char.IsLower(value[end]) == lower) end++;
            t.Inlines!.Add(new Run(value[i..end].ToUpperInvariant()) { FontSize = lower ? size * .78 : size });
            i = end;
        }
        return t;
    }

    public static Button MetalKey(string title, Action click, double size = 22)
    {
        var caption = Text(title, size, strong: true);
        caption.ClearValue(TextBlock.ForegroundProperty);
        caption.LetterSpacing = .4;
        caption.TextAlignment = TextAlignment.Center;
        var button = Link(caption, title, click);
        button.Classes.Add("key");
        button.Width = size == 22 ? 198 : 162;
        button.Height = size == 22 ? 56 : 48;
        return button;
    }

    public static Button Link(Control content, string label, Action action)
    {
        var button = new Button { Content = content, Classes = { "ink" } };
        AutomationProperties.SetName(button, label);
        button.Click += (_, _) => action();
        return button;
    }

    public static TextBlock Heading(string title, double size)
    {
        var t = Text("", size, strong: true, height: size * 1.12);
        t.LetterSpacing = -.9;
        t.Inlines!.Add(new Run(title[..1]) { Foreground = Wine });
        t.Inlines.Add(new Run(title[1..]));
        t.Margin = new Thickness(0, 5, 0, 13);
        return t;
    }

    public static Grid Grid(string columns = "*", string rows = "*") => new() {
        ColumnDefinitions = new ColumnDefinitions(columns), RowDefinitions = new RowDefinitions(rows)
    };

    public static void Place(this Grid grid, Control item, int col = 0, int row = 0)
    {
        Avalonia.Controls.Grid.SetColumn(item, col);
        Avalonia.Controls.Grid.SetRow(item, row);
        grid.Children.Add(item);
    }

    public static ScrollViewer Scroll(Control body) => new() {
        Content = body, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto
    };

    public static Border Rule() => new() { Height = 1, Background = Hairline, VerticalAlignment = VerticalAlignment.Center };

    public static Border DoubleRule() => new() {
        Height = 3, BorderBrush = Brush.Parse("#99805224"), BorderThickness = new Thickness(0, 1, 0, 1),
        VerticalAlignment = VerticalAlignment.Center
    };

    public static Grid Flourish()
    {
        var grid = Grid("*,Auto,*");
        grid.Margin = new Thickness(0, 14, 0, 6);
        grid.Place(DoubleRule());
        var flower = Text("✥", 18, Brush.Parse("#885226"), height: 24);
        flower.FontFamily = new FontFamily("Segoe UI Symbol");
        flower.Margin = new Thickness(12, 0);
        grid.Place(flower, 1);
        grid.Place(DoubleRule(), 2);
        return grid;
    }

    public static StackPanel Sections(string[] names, int selected, Action<int> choose)
    {
        var strip = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14,
            VerticalAlignment = VerticalAlignment.Center };
        for (int i = 0; i < names.Length; i++) {
            int item = i;
            if (i > 0) strip.Children.Add(Text("✦", 12, Wine));
            var title = Text(names[i], 20, i == selected ? Wine : Blue, true);
            if (i == selected) title.TextDecorations = TextDecorations.Underline;
            strip.Children.Add(Link(title, names[i], () => choose(item)));
        }
        return strip;
    }

    public static string Signed(long? value) => value?.ToString("+0;−0;0") ?? "—";

    public static StackPanel Table(string[] headings, IEnumerable<string[]> records, string? widths = null,
                                   double padding = 7)
    {
        var panel = new StackPanel();
        widths ??= headings.Length switch { 4 => "46*,16*,15*,23*", 3 => "49*,18*,33*", _ => "*,*" };
        void Row(string[] cells, bool header)
        {
            var row = Grid(widths);
            for (int i = 0; i < cells.Length; i++) {
                bool final = i == cells.Length - 1;
                var t = header ? Caps(cells[i], Brush.Parse("#6A321E")) :
                    Text(cells[i], 19, final ? Blue : Brown, final, 26);
                if (!header) t.FontFeatures = Figures;
                t.TextAlignment = i == 0 ? TextAlignment.Left : TextAlignment.Right;
                t.Margin = new Thickness(4, padding);
                row.Place(t, i);
            }
            panel.Children.Add(row);
            panel.Children.Add(header ? DoubleRule() : Rule());
        }
        Row(headings, true);
        foreach (var row in records) Row(row, false);
        return panel;
    }
}
