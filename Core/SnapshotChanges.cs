record QuantityChange(long Before, long After)
{
    public long Delta => After - Before;
}
record StackChange(int TroopId, string Id, string Name, bool IsPrisoner,
                   QuantityChange Count, QuantityChange Wounded);
record QuestStatus(string State, int Progression, string? Objective);
record QuestChange(int QuestId, string Id, string Title, string? Transition,
                   QuestStatus Before, QuestStatus After);
record CharacterChange(string Name, QuantityChange Value, string? SkillId = null);

static class SnapshotChanges
{
    private static QuantityChange Change(long before, long after) => new(before, after);
    private static object FloatChange(float before, float after) => new { before, after, delta = after - before };

    public static object Between(Snapshot previous, Snapshot current, string relation)
    {
        var a = previous.Info;
        var b = current.Info;
        return new {
            fromId = a.Id, toId = b.Id, relation,
            politics = a.Id == b.ParentId && previous.Politics != null ? current.Politics : null,
            time = new {
                before = new { a.CampaignDate, a.CampaignTime, a.GameTicks },
                after = new { b.CampaignDate, b.CampaignTime, b.GameTicks },
                deltaTicks = b.GameTicks - a.GameTicks,
                deltaHours = (b.GameTicks - a.GameTicks) / (double)NativeReader.TicksPerHour
            },
            observed = new {
                gold = Change(a.Gold, b.Gold),
                experience = Change(a.Experience, b.Experience),
                level = Change(a.Level, b.Level),
                health = FloatChange(a.Health, b.Health),
                morale = FloatChange(a.Morale, b.Morale),
                memberCount = Change(a.MemberCount, b.MemberCount),
                prisonerCount = Change(a.PrisonerCount, b.PrisonerCount),
                character = Character(previous, current),
                stacks = Roster(previous.Stacks, current.Stacks),
                quests = Quests(previous.QuestStates, current.QuestStates, relation == "forward")
            },
            calculated = new {
                maxHealth = Change(a.MaxHealth, b.MaxHealth),
                partyLimit = Change(a.PartyLimit, b.PartyLimit),
                weeklyWages = Change(a.WeeklyWages, b.WeeklyWages)
            }
        };
    }

    public static List<CharacterChange> Character(Snapshot previous, Snapshot current)
    {
        var changes = new List<CharacterChange>();
        void Add(string name, long? before, long? after, string? id = null)
        {
            if (before is long a && after is long b && a != b)
                changes.Add(new(name, Change(a, b), id));
        }
        Add("Level", previous.Info.Level, current.Info.Level);
        Add("Experience", previous.Info.Experience, current.Info.Experience);
        if (previous.Character is not { } a || current.Character is not { } b) return changes;
        Add("Strength", a.Strength, b.Strength);
        Add("Agility", a.Agility, b.Agility);
        Add("Intelligence", a.Intelligence, b.Intelligence);
        Add("Charisma", a.Charisma, b.Charisma);
        Add("Renown", a.Renown, b.Renown);
        Add("Honour", a.Honour, b.Honour);
        Add("Right to rule", a.RightToRule, b.RightToRule);
        if (a.Skills != null && b.Skills != null) {
            var old = a.Skills.ToDictionary(s => s.Id);
            foreach (var skill in b.Skills)
                if (old.TryGetValue(skill.Id, out var prior))
                    Add(skill.Name, prior.Level, skill.Level, skill.Id);
        }
        return changes;
    }

    public static IEnumerable<StackChange> Roster(TroopStack[] previous, TroopStack[] current)
    {
        // A troop type can appear multiple times, including on both sides of the roster.
        static Dictionary<(int TroopId, string Id, bool IsPrisoner), (string Name, long Count, long Wounded)>
            Totals(TroopStack[] stacks) => stacks
                .GroupBy(s => (s.TroopId, s.Id, s.IsPrisoner))
                .ToDictionary(g => g.Key, g => (g.First().Name, g.Sum(s => (long)s.Count), g.Sum(s => (long)s.RawWounded)));

        var before = Totals(previous);
        var after = Totals(current);
        foreach (var key in before.Keys.Union(after.Keys)) {
            var a = before.GetValueOrDefault(key);
            var b = after.GetValueOrDefault(key);
            if (a.Count == b.Count && a.Wounded == b.Wounded)
                continue;
            yield return new StackChange(key.TroopId, key.Id, b.Name ?? a.Name, key.IsPrisoner,
                Change(a.Count, b.Count), Change(a.Wounded, b.Wounded));
        }
    }

    public static IEnumerable<QuestChange> Quests(Quest[] previous, Quest[] current, bool forward)
    {
        if (previous.Length != current.Length)
            throw new InvalidDataException("Cannot compare different Native quest tables.");
        for (int i = 0; i < previous.Length; i++) {
            var a = previous[i];
            var b = current[i];
            if (a.Id != b.Id || a.QuestId != b.QuestId)
                throw new InvalidDataException("Native quest identifiers disagree.");
            if (a.Progression == b.Progression && a.Objective == b.Objective)
                continue;

            // Only ordered observations with explicit flags support directional labels.
            // Cleared journals and missing active bits cannot establish an outcome.
            string? transition = forward && a.State != b.State ? b.State switch {
                "active" => "activated",
                "completedSuccessfully" or "failed" => b.State,
                _ => null
            } : null;
            yield return new QuestChange(b.QuestId, b.Id, b.Title, transition,
                new QuestStatus(a.State, a.Progression, a.Objective),
                new QuestStatus(b.State, b.Progression, b.Objective));
        }
    }
}
