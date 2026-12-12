using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using static WarbandChronicle.Ink;

namespace WarbandChronicle;

static class TreasuryPage
{
    public static void Draw(StackPanel page, Entry[] entries, int index, double size, int section, Action<int> choose)
    {
        var ledger = Treasury.From(entries.Take(index + 1).Select(e => e.Info));
        var title = Grid("*,Auto");
        title.Place(Heading("Treasury", size));
        title.Place(Sections(["Balance", "History"], section, choose), 1);
        page.Children.Add(title);
        if (section == 1) {
            History(page, ledger);
            return;
        }

        var now = ledger.Rows[^1];
        var prior = index > 0 ? ledger.Rows[^2] : null;
        page.Children.Add(Table(["Denars", "Previous", "Current", "Change"], [
            ["Balance", prior?.Gold.ToString() ?? "—", now.Gold.ToString(), Signed(now.GoldChange)],
            ["Weekly wages", prior?.WeeklyWages.ToString() ?? "—", now.WeeklyWages.ToString(), Signed(now.WageChange)]
        ], "37*,21*,21*,21*"));
        var coverage = Text(ledger.EstimatedWeeks is double weeks
            ? $"Estimated coverage at current wages alone   ·   {weeks:0.##} weeks"
            : "No weekly wages recorded. Wage coverage does not apply.", 19, Blue, true);
        coverage.Margin = new Thickness(3, 9, 0, 0);
        page.Children.Add(coverage);
        page.Children.Add(Flourish());
        var graphTitle = Grid("*,Auto");
        graphTitle.Place(Caps("Balance by save"));
        graphTitle.Place(Text($"High  {ledger.Highest}     ·     Low  {ledger.Lowest} denars", 18, Brown, true), 1);
        page.Children.Add(graphTitle);
        page.Children.Add(new BalanceGraph(ledger) { Height = 118 });
    }

    static void History(StackPanel page, Treasury ledger)
    {
        page.Children.Add(Text("Balance and weekly wages in denars", 21, Blue, true));
        var rows = ledger.Rows.Select(r => new[] {
            $"{r.CampaignDate}   {r.CampaignTime}", r.Gold.ToString(), Signed(r.GoldChange),
            r.WeeklyWages.ToString(), Signed(r.WageChange)
        });
        page.Children.Add(Table(["Date & time", "Balance", "Change", "Wages", "Change"],
            rows, "34*,18*,16*,16*,16*"));
        page.Children.Add(Flourish());
        page.Children.Add(Table(["Balance changes", "Positive", "Negative", "Net"], [
            ["Total", Signed(ledger.PositiveChanges), Signed(ledger.NegativeChanges), Signed(ledger.NetChange)]
        ], "40*,20*,20*,20*"));
    }
}

// One position per recorded save, including when the game clock was paused.
sealed class BalanceGraph(Treasury ledger) : Control
{
    public override void Render(DrawingContext context)
    {
        var rows = ledger.Rows;
        double top = 18, bottom = Bounds.Height - 34;
        var rule = new Pen(Hairline, 1);
        var stroke = new Pen(Blue, 2);
        FormattedText Label(string value) => new(value, CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight, new Typeface(Book), 16, Brown);
        var high = Label(ledger.Highest.ToString());
        var low = Label(ledger.Lowest.ToString());
        double left = Math.Max(high.Width, low.Width) + 15, right = Bounds.Width - 9;
        if (right <= left || bottom <= top) return;
        double range = ledger.Highest - ledger.Lowest;
        void Guide(FormattedText label, double y)
        {
            context.DrawText(label, new Point(left - label.Width - 10, y - label.Height / 2));
            context.DrawLine(rule, new Point(left, y), new Point(right, y));
        }
        if (range == 0) Guide(high, (top + bottom) / 2);
        else {
            Guide(high, top);
            Guide(low, bottom);
            context.DrawLine(rule, new Point(left, (top + bottom) / 2), new Point(right, (top + bottom) / 2));
        }
        double step = rows.Count == 1 ? 0 : (right - left) / (rows.Count - 1);
        Point previous = default;
        bool sameDay = rows[0].CampaignDate == rows[^1].CampaignDate;
        for (int i = 0; i < rows.Count; i++) {
            var r = rows[i];
            double x = step == 0 ? (left + right) / 2 : left + i * step;
            double y = range == 0 ? (top + bottom) / 2 : top + (ledger.Highest - r.Gold) / range * (bottom - top);
            var point = new Point(x, y);
            if (i > 0) context.DrawLine(stroke, previous, point);
            bool end = i == 0 || i == rows.Count - 1;
            if (end || step >= 10) context.DrawEllipse(Wine, null, point, 4, 4);
            if (end || step >= (sameDay ? 60 : 205)) {
                var stamp = Label(sameDay ? r.CampaignTime : $"{r.CampaignDate}  {r.CampaignTime}");
                double start = Math.Clamp(x - stamp.Width / 2, 0, Math.Max(0, Bounds.Width - stamp.Width));
                context.DrawText(stamp, new Point(start, bottom + 8));
            }
            previous = point;
        }
    }
}
