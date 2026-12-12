record QuantityChange(long Before, long After)
{
    public long Delta => After - Before;
}
record StackChange(int TroopId, string Id, string Name, bool IsPrisoner,
                   QuantityChange Count, QuantityChange Wounded);
record QuestStatus(string State, int Progression, string? Objective);
record QuestChange(int QuestId, string Id, string Title, string? Transition,
                   QuestStatus Before, QuestStatus After);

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
