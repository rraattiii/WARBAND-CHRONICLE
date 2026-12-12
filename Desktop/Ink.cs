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
    public static readonly FontFamily Sans = new("Arial");
    static readonly FontFamily Semibold = new("avares://WarbandChronicle/Assets#Chronicle Semibold");
    public static readonly IBrush Brown = Brush.Parse("#35251A"), Wine = Brush.Parse("#832E20"),
        Blue = Brush.Parse("#274968"), Gold = Brush.Parse("#E7D2A3"), Hairline = Brush.Parse("#8091713D");

    public static TextBlock Text(string value, double size = 20, IBrush? color = null, bool strong = false,
                                 double? height = null) => new() {
        Text = value, FontFamily = strong ? Semibold : Book, FontSize = size, Foreground = color ?? Brown,
        LineHeight = height ?? size * 1.4, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center
    };

    public static TextBlock Caps(string value, IBrush? color = null, double size = 12, double spacing = 1.6)
    {
        var t = Text(value.ToUpperInvariant(), size, color ?? Wine, height: size + 3);
        t.FontFamily = Sans;
        t.FontWeight = FontWeight.Bold;
        t.LetterSpacing = spacing;
        return t;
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
        t.Margin = new Thickness(0, 10, 0, 14);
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

    public static Grid Flourish()
    {
        var grid = Grid("*,Auto,*");
        grid.Margin = new Thickness(0, 20, 0, 14);
        grid.Place(Rule());
        var flower = Text("✥", 18, Brush.Parse("#885226"), height: 24);
        flower.FontFamily = new FontFamily("Segoe UI Symbol");
        flower.Margin = new Thickness(12, 0);
        grid.Place(flower, 1);
        grid.Place(Rule(), 2);
        return grid;
    }

    public static StackPanel Table(string[] headings, IEnumerable<string[]> records)
    {
        var panel = new StackPanel();
        string widths = headings.Length switch { 4 => "46*,16*,16*,22*", 3 => "49*,18*,33*", _ => "*,*" };
        void Row(string[] cells, bool header)
        {
            var row = Grid(widths);
            for (int i = 0; i < cells.Length; i++) {
                bool final = i == cells.Length - 1;
                var t = header ? Caps(cells[i], Brush.Parse("#76512E"), 11, 1) :
                    Text(cells[i], 16, final ? Blue : Brown, height: 18);
                t.FontFamily = Sans;
                t.FontWeight = header || final ? FontWeight.Bold : FontWeight.Normal;
                t.TextAlignment = i == 0 ? TextAlignment.Left : TextAlignment.Right;
                t.Margin = new Thickness(3, 10, 3, 11);
                row.Place(t, i);
            }
            panel.Children.Add(row);
            panel.Children.Add(Rule());
        }
        Row(headings, true);
        foreach (var row in records) Row(row, false);
        return panel;
    }
}
