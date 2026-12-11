using System.Globalization;

// Native 1.174 only. Start immediately after the game log and walk the
// variable-sized records in file order. No fixed offsets into a particular slot.
sealed class NativeReader(SaveReader reader, string directory)
{
    private const int Hero = 0x10;
    private const int Prisoner = 0x01;
    private const int QuestActive = 0x100;
    private const int QuestFinished = 0x200;

    private record Troop(string Id, string Name, bool IsHero);
    private record Stack(int TroopId, string Id, string Name, int Count, int RawWounded, bool IsPrisoner);
    private record Quest(int QuestId, string Id, string Title, int Progression);

    public object Read(string player, int level, float rawDate, ulong ticks)
    {
        var troops = LoadTroops();
        string[] quests = Definitions("quests", "qst_").Select(row => row[0]).ToArray();
        reader.Skip(6 * 4 + 8 + 4 * 4); // Reserved fields and rest settings.
        for (int i = 0; i < 9; i++)
            SkipText(); // Troop class names.
        reader.SkipArray("global variable", 8);
        reader.Skip((long)TableCount("triggers") * 28);
        reader.Skip((long)TableCount("simple_triggers") * 8);
        var activeQuests = ReadQuests(quests);
        SkipWorldTables();
        var (partyName, stacks) = ReadParties(troops, player);
        SkipStackDetails(stacks, troops);
        SkipMapEvents();
        var (troopLevel, gold, goldOffset) = ReadTroops(troops.Length);
        reader.Skip(42 * 4);
        int items = TableCount("item_kinds1");
        for (int i = 0; i < items; i++)
            SkipSlots();
        reader.Skip(2 * 8 + 4 * 4); // Player face keys and battle counters.
        if (reader.Position != reader.BaseStream.Length)
            throw new InvalidDataException($"Unexpected trailing data at byte {reader.Position}");

        return new {
            campaignDate = CampaignDate(rawDate, ticks),
            partyNameMatchesPlayer = partyName == player,
            troopLevel, levelMatchesHeader = troopLevel == level,
            gold, goldOffset,
            memberCount = stacks.Where(s => !s.IsPrisoner).Sum(s => (long)s.Count),
            prisonerCount = stacks.Where(s => s.IsPrisoner).Sum(s => (long)s.Count),
            stacks, activeQuests
        };
    }

    private static string CampaignDate(float rawDate, ulong ticks)
    {
        // Native's game_get_date_text starts at March 23, 1257 and uses
        // a leap day every fourth year. The header stores hours as a float.
        double hours = ticks / 100_000.0;
        if (Math.Abs(hours - rawDate) > Math.Max(0.00001, hours * 1e-6))
            throw new InvalidDataException("Header date and game clock disagree");
        var calendar = new JulianCalendar();
        var start = calendar.ToDateTime(1257, 3, 23, 0, 0, 0, 0);
        var date = start.AddDays(Math.Floor(hours / 24));
        return FormattableString.Invariant(
            $"{calendar.GetYear(date):D4}-{calendar.GetMonth(date):D2}-{calendar.GetDayOfMonth(date):D2}");
    }

    private int TableCount(string table, int? expected = null)
    {
        if (expected is null) {
            string path = Path.Combine(directory, table + ".txt");
            if (!int.TryParse(File.ReadLines(path).Skip(1).FirstOrDefault(), out int declared))
                throw new InvalidDataException($"Missing Native {table} table size");
            expected = declared;
        }
        int size = reader.Count(table, 4);
        if (size != expected)
            throw new InvalidDataException($"Native {table} count mismatch at byte {reader.Position - 4}");
        return size;
    }

    private string[][] Definitions(string table, string prefix)
    {
        using var file = File.OpenText(Path.Combine(directory, table + ".txt"));
        file.ReadLine();
        if (!int.TryParse(file.ReadLine(), out int count) || count is < 1 or > 1_000_000)
            throw new InvalidDataException($"Invalid Native {table} table size");
        var rows = new List<string[]>();
        while (file.ReadLine() is string line) {
            if (line.TrimStart().StartsWith(prefix, StringComparison.Ordinal))
                rows.Add(line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        }
        if (rows.Count != count)
            throw new InvalidDataException($"Incomplete Native {table} definitions");
        return rows.ToArray();
    }

    private Troop[] LoadTroops()
    {
        var rows = Definitions("troops", "trp_");
        var troops = new Troop[rows.Length];
        for (int i = 0; i < rows.Length; i++) {
            var row = rows[i];
            if (row.Length < 5 || !ulong.TryParse(row[4], out ulong flags))
                throw new InvalidDataException($"Invalid Native troop definition {i}");
            troops[i] = new Troop(row[0], row[1].Replace('_', ' '), (flags & Hero) != 0);
        }
        if (troops[0].Id != "trp_player" || !troops[0].IsHero)
            throw new InvalidDataException("Expected the Native player hero at troop 0");
        return troops;
    }

    private void SkipText() => reader.SkipArray("text byte", 1);
    private void SkipSlots() => reader.SkipArray("slot", 8);

    private void SkipNotes()
    {
        for (int i = 0; i < 16; i++) {
            SkipText();
            reader.Skip(4 + 4 + 1); // Value, tableau ID, availability.
        }
    }

    private List<Quest> ReadQuests(string[] ids)
    {
        int count = TableCount("quests", ids.Length);
        var active = new List<Quest>();
        for (int i = 0; i < count; i++) {
            int progression = reader.ReadInt32();
            reader.Skip(12); // Giver, number and start time.
            string title = reader.Text();
            SkipText(); // Description.
            SkipText(); // Giver name.
            SkipNotes();
            SkipSlots();
            if ((progression & (QuestActive | QuestFinished)) == QuestActive)
                active.Add(new Quest(i, ids[i], title, progression));
        }
        return active;
    }

    private void SkipWorldTables()
    {
        int pages = TableCount("info_pages");
        for (int i = 0; i < pages; i++)
            SkipNotes();
        int scenes = TableCount("scenes");
        for (int i = 0; i < scenes; i++)
            SkipSlots();
        int factions = TableCount("factions");
        for (int i = 0; i < factions; i++) {
            SkipSlots();
            reader.Skip(factions * 4L); // One relation per faction.
            SkipText();
            reader.Skip(1 + 4 + 4);
            SkipNotes();
        }
        reader.SkipArray("map track", 24);
        int templates = TableCount("party_templates");
        for (int i = 0; i < templates; i++) {
            reader.Skip(3 * 4);
            SkipSlots();
        }
    }

    private (string Name, Stack[] Stacks) ReadParties(Troop[] troops, string player)
    {
        int parties = reader.Count("party", 4);
        reader.Skip(4); // Lifetime number created.
        string name = "";
        Stack[]? stacks = null;
        for (int i = 0; i < parties; i++) {
            if (!reader.ValidRecord())
                continue;
            reader.Skip(8); // Raw and runtime IDs.
            string id = reader.Text();
            string partyName = reader.Text();
            reader.Skip(8 + 8 * 4 + 7 * 4); // Flags, AI fields, map coordinates.
            if (i == 0) {
                if (id != "p_main_party")
                    throw new InvalidDataException("Expected p_main_party at party 0");
                name = partyName;
                stacks = ReadStacks(troops, player);
            } else {
                reader.SkipArray("party stack", 16);
            }
            reader.Skip(4 + 1); // Bearing and renamed flag.
            SkipText();
            reader.Skip(9 * 4 + 8); // Morale through marshall, then ignore-player timer.
            reader.Skip(6 * 4 + 2 * 4 + 1); // Map icons and post-1161 attachment fields.
            reader.SkipArray("attached party", 4);
            reader.SkipArray("particle system", 4);
            SkipNotes();
            SkipSlots();
        }
        return (name, stacks ?? throw new InvalidDataException("Missing main party"));
    }

    private Stack[] ReadStacks(Troop[] troops, string player)
    {
        int count = reader.Count("main party stack", 16);
        var stacks = new Stack[count];
        for (int i = 0; i < count; i++) {
            int id = reader.ReadInt32();
            int quantity = reader.ReadInt32();
            int wounded = reader.ReadInt32();
            int flags = reader.ReadInt32();
            if ((uint)id >= troops.Length || quantity < 0 || wounded < 0 || wounded > quantity)
                throw new InvalidDataException($"Invalid main party stack at byte {reader.Position - 16}");
            var troop = troops[id];
            stacks[i] = new Stack(id, troop.Id, id == 0 ? player : troop.Name,
                quantity, wounded, (flags & Prisoner) != 0);
        }
        return stacks;
    }

    private void SkipStackDetails(Stack[] stacks, Troop[] troops)
    {
        for (int i = 0; i < stacks.Length; i++) {
            if (troops[stacks[i].TroopId].IsHero)
                continue;
            reader.Skip(8); // Experience and upgradeable count.
            if (i < 32)
                reader.Skip(32 * 4); // Troop appearance seeds.
        }
    }

    private void SkipMapEvents()
    {
        int count = reader.Count("map event", 4);
        reader.Skip(4);
        for (int i = 0; i < count; i++) {
            if (!reader.ValidRecord())
                continue;
            reader.Skip(4);
            SkipText();
            reader.Skip(9 * 4 + 8 + 4);
        }
    }

    private (int Level, uint Gold, long Offset) ReadTroops(int expected)
    {
        int count = TableCount("troops", expected);
        (int Level, uint Gold, long Offset) player = default;
        for (int i = 0; i < count; i++) {
            SkipSlots();
            reader.Skip(4 * 4 + 7 * 4 + 24); // Attributes, proficiencies and packed skills.
            SkipNotes();
            ulong flags = reader.ReadUInt64();
            reader.Skip(4 * 4); // Site and unspent points.
            int level = reader.ReadInt32();
            if ((flags & Hero) != 0) {
                long offset = reader.Position;
                uint gold = reader.ReadUInt32();
                if (i == 0)
                    player = (level, gold, offset);
                reader.Skip(12 + (96 + 10) * 8 + 4 * 8); // Stats, inventory, equipment, face.
                if (reader.ReadBoolean()) {
                    SkipText();
                    SkipText();
                }
            } else if (i == 0) {
                throw new InvalidDataException("Player troop lacks the hero inventory flag");
            }
            reader.Skip(4); // Troop class.
        }
        return player;
    }
}
