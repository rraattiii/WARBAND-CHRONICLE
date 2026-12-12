using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using static WarbandChronicle.Ink;

namespace WarbandChronicle;

static class CharacterPage
{
    public static void Draw(StackPanel page, Entry[] entries, int index, double size, int section, Action<int> choose)
    {
        var entry = entries[index];
        var s = entry.Info;
        var title = Grid("*,Auto");
        var name = Heading(string.IsNullOrWhiteSpace(s.Player) ? "Character" : s.Player, size);
        name.Margin = new Thickness(0, 4, 10, 5);
        title.Place(name);
        title.Place(Text($"Level {s.Level}    ·    Health  {s.Health:0.##} / {s.MaxHealth}", 20, Blue, true), 1);
        page.Children.Add(title);
        page.Children.Add(Sections(["Overview", "Skills", "Proficiencies", "Progression"], section, choose));
        var line = DoubleRule();
        line.Margin = new Thickness(0, 6, 0, 10);
        page.Children.Add(line);

        if (section == 3) {
            Progression(page, entries, index);
            return;
        }
        if (section == 0) Experience(page, s);
        if (entry.Save.Character is not { } c) {
            page.Children.Add(Text("Character details are missing. Import the original save into this campaign to fill the matching entry.", 19));
            return;
        }
        switch (section) {
            case 1: Skills(page, entry, c); break;
            case 2: Proficiencies(page, entry, c); break;
            default: Overview(page, entry, c); break;
        }
    }

    static void Experience(StackPanel page, SnapshotInfo s)
    {
        var progress = ExperienceProgress.At(s.Level, s.Experience);
        var summary = Grid("*,Auto");
        summary.Place(Text(progress == null ? $"{s.Experience} XP" : $"{s.Experience} / {progress.Target} XP", 21, Brown, true));
        summary.Place(Text(progress == null ? "Next threshold unavailable" :
            $"Estimated   ·   {progress.Remaining} XP to level {s.Level + 1}", 19, Wine, true), 1);
        page.Children.Add(summary);
        if (progress?.Fraction is double fraction) {
            var fill = Grid();
            fill.ColumnDefinitions[0].Width = new GridLength(fraction, GridUnitType.Star);
            fill.ColumnDefinitions.Add(new ColumnDefinition(1 - fraction, GridUnitType.Star));
            fill.Place(new Border { Background = Wine });
            page.Children.Add(new Border { BorderThickness = new Thickness(1), BorderBrush = Hairline,
                Padding = new Thickness(1), Margin = new Thickness(0, 5, 0, 13),
                Height = 9, Background = Brush.Parse("#22643A13"), Child = fill });
        }
    }

    static StackPanel Column(string title)
    {
        var column = new StackPanel();
        column.Children.Add(Caps(title));
        column.Children.Add(DoubleRule());
        return column;
    }

    static void Line(StackPanel column, string name, string value, string? change = null)
    {
        var row = Grid("*,Auto,Auto");
        row.Margin = new Thickness(2, 2);
        row.Place(Text(name, 19, height: 25));
        var amount = Text(value, 19, Blue, true, 25);
        amount.FontFeatures = Figures;
        row.Place(amount, 1);
        if (change != null) row.Place(Text($"   ({change})", 17, Wine, true), 2);
        column.Children.Add(row);
        column.Children.Add(Rule());
    }

    static void Overview(StackPanel page, Entry entry, CharacterStats c)
    {
        var grid = Grid("*,32,*");
        var traits = Column("Attributes");
        var standing = Column("Standing");
        void Row(StackPanel column, string key, long? value)
        {
            var change = entry.Progression.Find(x => x.SkillId == null && x.Name == key);
            Line(column, key, value?.ToString() ?? "—", change == null ? null : Signed(change.Value.Delta));
        }
        Row(traits, "Strength", c.Strength);
        Row(traits, "Agility", c.Agility);
        Row(traits, "Intelligence", c.Intelligence);
        Row(traits, "Charisma", c.Charisma);
        Row(standing, "Renown", c.Renown);
        Row(standing, "Honour", c.Honour);
        Row(standing, "Right to rule", c.RightToRule);
        grid.Place(traits);
        grid.Place(standing, 2);
        page.Children.Add(grid);
        var points = Grid("Auto,*,*,1.25*");
        points.Margin = new Thickness(0, 15, 0, 6);
        points.Place(Caps("Unspent points", size: 17));
        string[] labels = [$"Attribute  {c.AttributePoints}", $"Skill  {c.SkillPoints}", $"Proficiency  {c.ProficiencyPoints}"];
        for (int i = 0; i < labels.Length; i++) {
            var amount = Text(labels[i], 18, Blue, true);
            amount.FontFeatures = Figures;
            amount.TextAlignment = TextAlignment.Right;
            points.Place(amount, i + 1);
        }
        page.Children.Add(points);
        page.Children.Add(DoubleRule());
    }

    static void Skills(StackPanel page, Entry entry, CharacterStats c)
    {
        if (c.Skills == null) {
            page.Children.Add(Text("Skill definitions unavailable. Re-import with the matching Native skills.txt file."));
            return;
        }
        var grid = Grid("*,32,*");
        var left = new StackPanel { Spacing = 12 };
        var right = new StackPanel { Spacing = 12 };
        foreach (string key in new[] { "Strength", "Agility", "Intelligence", "Charisma" }) {
            var group = Column(key);
            foreach (var skill in c.Skills.Where(x => x.Attribute == key)) {
                var change = entry.Progression.Find(x => x.SkillId == skill.Id);
                Line(group, skill.Name, skill.Level.ToString(), change == null ? null : Signed(change.Value.Delta));
            }
            (key is "Strength" or "Agility" ? left : right).Children.Add(group);
        }
        grid.Place(left);
        grid.Place(right, 2);
        page.Children.Add(grid);
        if (entry.Parent != null)
            page.Children.Add(Text(entry.Parent.Character?.Skills == null ? "Previous skill levels unavailable." :
                "Changes from the preceding save appear in brackets.", 17));
    }

    static void Proficiencies(StackPanel page, Entry entry, CharacterStats c)
    {
        string[] names = ["One-handed", "Two-handed", "Polearms", "Archery", "Crossbows", "Throwing", "Firearms (unused in Native)"];
        var previous = entry.Parent?.Character?.Proficiencies;
        page.Children.Add(Table(["Proficiency", "Previous", "Current"],
            names.Select((name, i) => new[] { name, previous?[i].ToString("0.###") ?? "—",
                c.Proficiencies[i].ToString("0.###") }), "52*,24*,24*", padding: 5));
    }

    static void Progression(StackPanel page, Entry[] entries, int index)
    {
        var info = entries[index].Info;
        page.Children.Add(Text($"Level {info.Level}   ·   {info.Experience} XP", 21, Blue, true));
        if (index == 0) {
            page.Children.Add(Text("This first save is the starting point for comparisons."));
            return;
        }
        for (int i = index; i > 0; i--) {
            var e = entries[i];
            var before = entries[i - 1];
            static string Stamp(Entry x) => $"{Entry.Date(x.Info)}   {x.Info.CampaignTime}";
            var title = Caps($"{Stamp(before)}   →   {Stamp(e)}", size: 17);
            title.Margin = new Thickness(0, 12, 0, 4);
            page.Children.Add(title);
            page.Children.Add(DoubleRule());
            foreach (var change in e.Progression)
                Line(page, change.Name, $"{change.Value.Before}  →  {change.Value.After}", Signed(change.Value.Delta));
            if (e.Progression.Count == 0) page.Children.Add(Text("No changes in the recorded progression fields.", 18));
            static bool Incomplete(CharacterStats? c) =>
                c is not { Skills: not null, Renown: not null, Honour: not null, RightToRule: not null };
            if (Incomplete(e.Save.Character) || Incomplete(before.Save.Character))
                page.Children.Add(Text("Partial comparison. Some character fields are unavailable.", 17, Wine));
        }
    }
}
