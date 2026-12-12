record NativeState(string CampaignDate, string CampaignTime, bool PartyNameMatchesPlayer,
                   int TroopLevel, bool LevelMatchesHeader, uint Gold, long GoldOffset,
                   int Experience, float Health, long MaxHealth, long PartyLimit, float Morale,
                   TroopStack[] Stacks, Quest[] QuestStates, CharacterStats Character, List<Noble> Nobles,
                   RealmState Realm, Settlement[] Settlements, Provisions? Stores = null)
{
    internal byte[] Face { get; init; } = [];
    public ExperienceProgress? Progress => LevelMatchesHeader ? ExperienceProgress.At(TroopLevel, Experience) : null;
    public double HealthPercent => 100.0 * Health / MaxHealth;
    public long MemberCount => Stacks.Where(s => !s.IsPrisoner).Sum(s => (long)s.Count);
    public long PrisonerCount => Stacks.Where(s => s.IsPrisoner).Sum(s => (long)s.Count);
    public long WeeklyWages => Stacks.Sum(s => s.WeeklyWages);
    public IEnumerable<Quest> ActiveQuests => QuestStates.Where(q => q.Active && !q.Finished);
}

record TroopStack(int TroopId, string Id, string Name, int Count, int RawWounded, bool IsPrisoner)
{
    public int WeeklyWagePerTroop { get; set; }
    public long WeeklyWages => (long)WeeklyWagePerTroop * Count;
}

record QuestNote(int Index, string Text);

record Quest(int QuestId, string Id, string Title, int Progression, int GiverTroopId,
             List<QuestNote> Notes)
{
    // Progress is the low byte. The engine can retain several state bits at once.
    public int ProgressValue => Progression & 0xff;
    public bool Active => (Progression & 0x100) != 0;
    public bool Finished => (Progression & 0x200) != 0;
    public bool Succeeded => (Progression & 0x400) != 0;
    public bool Failed => (Progression & 0x800) != 0;
    public bool Concluded => (Progression & 0x1000) != 0;

    public string State => (Finished, Succeeded, Failed) switch {
        (_, true, true) => "conflicting",
        (true, true, false) => "completedSuccessfully",
        (true, false, true) => "failed",
        (true, false, false) => "finished",
        _ when Active => "active",
        _ when Concluded => "concluded",
        _ when Progression == ProgressValue => "unmarked",
        _ => "unknown"
    };

    // Native's start_quest writes the resolved objective to journal note 2.
    // end_quest and cancel_quest can both clear the journal.
    public string? Objective => Notes.FirstOrDefault(note => note.Index == 2)?.Text;
}
