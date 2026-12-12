using Avalonia.Controls;
using static WarbandChronicle.Ink;
using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

static class ArmyLedger
{
    static string Value(int? n) => n?.ToString() ?? "—";

    public static void Draw(StackPanel page, Entry[] path, int section)
    {
        var now = path[^1].Save;
        var food = now.Stores;
        var prior = path[^1].Parent;
        int? current = Provisions.Points(now.Info.Morale), previous = Provisions.Points(prior?.Info.Morale);
        if (section == 1) {
            int? change = current - previous;
            page.Children.Add(Table(["Current", "Previous", "Change"], [
                [Value(current), Value(previous), change?.ToString("+0;-0;0") ?? "—"]
            ], "*,*,*"));
            page.Children.Add(Text(change switch {
                < 0 => "Morale fell since the previous save.",
                > 0 => "Morale improved since the previous save.",
                0 => "Morale held steady.",
                _ => "There is no comparison for this record."
            }, 22, Wine, true));
            page.Children.Add(Text("The scale runs from 0 to 100. We round the company’s saved morale to the nearest point.", 18));
            page.Children.Add(Flourish());
            var leadership = now.Character?.Skills?.FirstOrDefault(s => s.Id == "skl_leadership");
            page.Children.Add(Table(["Company circumstances", "Recorded"], [
                ["Leadership skill", Value(leadership?.Level)],
                ["Company excluding you", Digits(Math.Max(0, now.Info.MemberCount - 1))],
                ["Kinds of food", Value(food?.Variety)],
                ["Food allowance in Native’s calculation", food?.FoodBonus is int b ? (b == 0 ? "−30" : $"+{b}") : "—"]
            ], "72*,28*"));
            page.Children.Add(Text("Native counts each kind of edible food once. The allowance applies to the morale calculation. Recent events and individual troops’ feelings cannot be separated here.", 18, Blue));
        } else if (section == 2) {
            if (food == null) {
                page.Children.Add(Text("The inventory is missing from this record. Import the same save again to fill it in."));
                return;
            }
            if (food.Total == 0) page.Children.Add(Text("No usable food was found in the recorded inventory.", 21, Wine, true));
            if (!food.Complete) page.Children.Add(Text("Some items or quantities are unknown. A complete count is unavailable.", 20, Wine));
            if (food.Variety < prior?.Stores?.Variety) page.Children.Add(Text("We carry fewer kinds of food than before.", 20, Wine));
            if (food.Total > 0) {
                page.Children.Add(Text($"{Count(food.Total.Value, "unit")} of food    ·    {Count(food.Variety!.Value, "kind")} available.", 22, Wine, true));
                if (food.Days(now.Info.MemberCount) is double days)
                    page.Children.Add(Text($"Estimated supply at this strength · {(days < 1 ? "less than a day" : days < 1.05 ? "one day" : $"{days:0.#} days")}", 20, Blue));
            }
            page.Children.Add(Text($"Native checks every 14 hours. At this strength a check uses {ValueMeal()}. Spoilage, changes in the ranks and the next meal time can shorten the estimate.", 18));
            string ValueMeal() => Provisions.PerMeal(now.Info.MemberCount) is long n ? Count(n, "unit") : "an unknown amount";
            var groups = food.Food.GroupBy(f => (f.Code, f.Name, f.Condition, f.Spoiled));
            if (food.Food.Length != 0)
                page.Children.Add(Table(["Food", "Condition", "Stacks", "Usable units"], groups.Select(g =>
                    new[] { g.Key.Name, g.Key.Condition, Digits(g.Count()), g.Key.Spoiled ? "0" :
                        g.Any(x => x.Units == null) ? "—" : Value(g.Sum(x => x.Units)) }), "34*,26*,15*,25*"));
        } else {
            var scores = path.Select(e => Provisions.Points(e.Info.Morale)).ToArray();
            var steps = scores.Skip(1).Select((n, i) => n - scores[i]).ToArray();
            page.Children.Add(Table(["Highest", "Lowest", "Largest rise", "Largest fall"], [
                [Value(scores.Max()), Value(scores.Min()), Value(steps.Where(x => x > 0).Max()), Value(steps.Where(x => x < 0).Min())]
            ], "*,*,*,*"));
            page.Children.Add(Flourish());
            page.Children.Add(Table(["Save", "Company", "Morale", "Food units"], path.Reverse().Select(e =>
                new[] { $"{Entry.Date(e.Info)} · {e.Info.CampaignTime}", Digits(e.Info.MemberCount),
                    Value(Provisions.Points(e.Info.Morale)), Value(e.Save.Stores?.Total) }), "44*,19*,17*,20*"));
        }
    }
}
