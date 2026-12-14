using System.Globalization;

// Native 1.174 only. Start immediately after the game log and walk the
// variable-sized records in file order. No fixed offsets into a particular slot.
sealed partial class NativeReader(SaveReader reader, string directory)
{
    private const int Hero = 0x10;
    private const int Mounted = 0x400;
    private const int Prisoner = 0x01;
    internal const ulong TicksPerHour = 100_000;

    private enum WageGroup { Regular, Mercenary, Companion, Unpaid }
    private record Troop(string Id, string Name, bool IsHero, WageGroup Group);
    private record Player(int Level, uint Gold, long GoldOffset, int Experience, float Health,
                          long MaxHealth, long PartyLimit, CharacterStats Character);

    public NativeState Read(string player, int level, float rawDate, ulong ticks)
    {
        if (level < 0) throw new InvalidDataException("Negative player level in the save header.");
        var troops = LoadTroops();
        string[] quests = Definitions("quests", "qst_").Select(row => row[0]).ToArray();
        reader.Skip(6 * 4 + 8 + 4 * 4); // Reserved fields and rest settings.
        for (int i = 0; i < 9; i++)
            SkipText(); // Troop class names.
        var (honour, rule, membership) = ReadGlobals();
        reader.Skip((long)TableCount("triggers") * 28);
        reader.Skip((long)TableCount("simple_triggers") * 8);
        var questStates = ReadQuests(quests);
        ReadWorldTables();
        var (partyName, stacks, morale) = ReadParties(troops, player);
        SkipStackDetails(stacks, troops);
        SkipMapEvents();
        var hero = ReadTroops(troops, stacks, honour, rule);
        reader.Skip(42 * 4);
        int items = TableCount("item_kinds1");
        var food = ReadProvisions(items);
        var face = reader.ReadBytes(16);
        reader.Skip(16); // Battle counters.
        if (reader.Position != reader.BaseStream.Length)
            throw new InvalidDataException($"Unexpected trailing data at byte {reader.Position}");

        var (campaignDate, campaignTime) = CampaignClock(rawDate, ticks);
        var realm = Realm(player, membership);
        return new NativeState(campaignDate, campaignTime, partyName == player,
            hero.Level, hero.Level == level, hero.Gold, hero.GoldOffset,
            hero.Experience, hero.Health, hero.MaxHealth, hero.PartyLimit, morale,
            stacks, questStates, hero.Character, nobles, realm, Settlements(realm), food) { Face = face };
    }

    private static (string Date, string Time) CampaignClock(float rawDate, ulong ticks)
    {
        // Native's game_get_date_text starts at March 23, 1257 and uses
        // a leap day every fourth year. The header stores hours as a float.
        double hours = (double)ticks / TicksPerHour;
        if (Math.Abs(hours - rawDate) > Math.Max(0.00001, hours * 1e-6))
            throw new InvalidDataException("Header date and game clock disagree");
        var calendar = new JulianCalendar();
        var start = calendar.ToDateTime(1257, 3, 23, 0, 0, 0, 0);
        var date = start.AddDays(ticks / (24 * TicksPerHour));
        string day = FormattableString.Invariant(
            $"{calendar.GetYear(date):D4}-{calendar.GetMonth(date):D2}-{calendar.GetDayOfMonth(date):D2}");
        // The stored hour counter spans days. Convert only the remainder to time of day.
        ulong minutes = ticks % (24 * TicksPerHour) * 60 / TicksPerHour;
        return (day, FormattableString.Invariant($"{minutes / 60:D2}:{minutes % 60:D2}"));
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
        // Some Native tutorial items deliberately share a code. Troops and
        // quests are keyed by their codes across snapshots and must be unique.
        if (table is "troops" or "quests" && rows.Select(r => r[0]).Distinct(StringComparer.Ordinal).Count() != count)
            throw new InvalidDataException($"Duplicate Native {table} identifier.");
        return rows.ToArray();
    }

    private Troop[] LoadTroops()
    {
        var rows = Definitions("troops", "trp_");
        var troops = new Troop[rows.Length];
        var group = WageGroup.Regular;
        for (int i = 0; i < rows.Length; i++) {
            var row = rows[i];
            if (row.Length < 5 || !ulong.TryParse(row[4], out ulong flags))
                throw new InvalidDataException($"Invalid Native troop definition {i}");
            // Native's wage script uses half-open ranges in the module's troop order.
            group = row[0] switch {
                "trp_watchman" => WageGroup.Mercenary,
                "trp_npc1" => WageGroup.Companion,
                "trp_kingdom_1_pretender" => WageGroup.Unpaid,
                "trp_mercenaries_end" or "trp_kingdom_1_lord" or "trp_knight_1_1_wife" => WageGroup.Regular,
                _ => group
            };
            var rate = row[0] is "trp_player" or "trp_kidnapped_girl" ? WageGroup.Unpaid : group;
            troops[i] = new Troop(row[0], row[1].Replace('_', ' '), (flags & Hero) != 0, rate);
        }
        if (troops[0].Id != "trp_player" || !troops[0].IsHero)
            throw new InvalidDataException("Expected the Native player hero at troop 0");
        return troops;
    }

    private void SkipText() => reader.SkipArray("text byte", 1);
    private void SkipSlots() => reader.SkipArray("slot", 8);

    private void ReadNotes(List<QuestNote>? notes = null)
    {
        for (int i = 0; i < 16; i++) {
            if (notes is null) {
                SkipText();
            } else {
                string text = reader.Text();
                if (!string.IsNullOrWhiteSpace(text))
                    notes.Add(new QuestNote(i, text));
            }
            reader.Skip(4 + 4 + 1); // Value, tableau ID, availability.
        }
    }

    private Quest[] ReadQuests(string[] ids)
    {
        int count = TableCount("quests", ids.Length);
        var quests = new Quest[count];
        for (int i = 0; i < count; i++) {
            int progression = reader.ReadInt32();
            int giverTroopId = reader.ReadInt32();
            reader.Skip(8); // Number and start time.
            string title = reader.Text();
            SkipText(); // Module description may contain unresolved placeholders.
            SkipText(); // Giver name.
            var notes = new List<QuestNote>();
            ReadNotes(notes);
            SkipSlots();
            quests[i] = new Quest(i, ids[i], title, progression, giverTroopId, notes);
        }
        return quests;
    }

    private void ReadWorldTables()
    {
        int pages = TableCount("info_pages");
        for (int i = 0; i < pages; i++)
            ReadNotes();
        int scenes = TableCount("scenes");
        for (int i = 0; i < scenes; i++)
            SkipSlots();
        int factionCount = TableCount("factions");
        foreach (var code in FactionCodes(factionCount)) ReadFaction(code, factionCount);
        reader.SkipArray("map track", 24);
        int templates = TableCount("party_templates");
        for (int i = 0; i < templates; i++) {
            reader.Skip(3 * 4);
            SkipSlots();
        }
    }

    private (string Name, TroopStack[] Stacks, float Morale) ReadParties(Troop[] troops, string player)
    {
        int parties = reader.Count("party", 4);
        reader.Skip(4); // Lifetime number created.
        string name = "";
        float morale = 0;
        TroopStack[]? stacks = null;
        var placeCodes = new HashSet<string>(StringComparer.Ordinal);
        var placeIds = new HashSet<int>();
        for (int i = 0; i < parties; i++) {
            if (!reader.ValidRecord())
                continue;
            reader.Skip(4); // Raw index
            int runtime = reader.ReadInt32();
            string id = reader.Text();
            if (i != 0 && id == "p_main_party")
                throw new InvalidDataException("Duplicate main party.");
            string partyName = reader.Text();
            int? type = CenterType(id);
            if (type is 2 or 3) centers[runtime] = partyName;
            reader.Skip(8 + 2 * 4); // Flags, menu, template.
            int faction = reader.ReadInt32();
            reader.Skip(5 * 4 + 4 * 4); // AI, initial and target positions.
            float x = reader.ReadSingle(), y = reader.ReadSingle();
            reader.Skip(4);
            GarrisonStack[]? roster = null;
            if (i == 0) {
                if (id != "p_main_party")
                    throw new InvalidDataException("Expected p_main_party at party 0");
                name = partyName;
                stacks = ReadStacks(troops, player);
                foreach (var stack in stacks.Where(s => s.IsPrisoner && s.Count > 0))
                    PartyMember(runtime, name, stack.TroopId, true, false);
            } else {
                roster = ReadPartyMembers(runtime, partyName, troops, type != null);
            }
            reader.Skip(4 + 1); // Bearing and renamed flag.
            SkipText();
            float partyMorale = reader.ReadSingle();
            if (i == 0) {
                if (!float.IsFinite(partyMorale))
                    throw new InvalidDataException($"Invalid morale at byte {reader.Position - 4}");
                morale = partyMorale;
            }
            reader.Skip(8 * 4 + 8); // Hunger through marshall, then ignore-player timer.
            reader.Skip(6 * 4 + 2 * 4 + 1); // Map icons and post-1161 attachment fields.
            reader.SkipArray("attached party", 4);
            reader.SkipArray("particle system", 4);
            ReadNotes();
            if (type != null) {
                var values = ReadSlots(138);
                if (Slot(values, 0) == type) {
                    if (!placeCodes.Add(id) || !placeIds.Add(runtime))
                        throw new InvalidDataException("Duplicate settlement identifier.");
                    places.Add(new(runtime, id, partyName, faction, x, y, values, roster));
                }
            } else SkipSlots();
        }
        return (name, stacks ?? throw new InvalidDataException("Missing main party"), morale);
    }

    // A stack is a troop type, not a soldier. Bound materialised rolls across
    // all parties while allowing large quantities and over-capacity armies.
    private int remainingStacks = 1_000_000;
    private int StackCount(string field)
    {
        int count = reader.Count(field, 16, Math.Min(65_536, remainingStacks));
        remainingStacks -= count;
        return count;
    }

    private TroopStack[] ReadStacks(Troop[] troops, string player)
    {
        int count = StackCount("main party stack");
        var heroes = new HashSet<int>();
        var stacks = new TroopStack[count];
        for (int i = 0; i < count; i++) {
            int id = reader.ReadInt32();
            int quantity = reader.ReadInt32();
            int wounded = reader.ReadInt32();
            int flags = reader.ReadInt32();
            if ((uint)id >= troops.Length || quantity < 0 || wounded < 0 || wounded > quantity)
                throw new InvalidDataException($"Invalid main party stack at byte {reader.Position - 16}");
            var troop = troops[id];
            if (troop.IsHero && (quantity != 1 || !heroes.Add(id) || (id == 0 && (flags & Prisoner) != 0)))
                throw new InvalidDataException("Invalid or duplicate hero in the main party.");
            stacks[i] = new TroopStack(id, troop.Id, id == 0 ? player : troop.Name,
                quantity, wounded, (flags & Prisoner) != 0);
        }
        if (!heroes.Contains(0))
            throw new InvalidDataException("Missing player in the main party.");
        return stacks;
    }

    private void SkipStackDetails(TroopStack[] stacks, Troop[] troops)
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

    private (long? Honour, long? RightToRule, long? Membership) ReadGlobals()
    {
        // Native allocates more global slots than there are names in variables.txt.
        int count = reader.Count("global variable", 8);
        long start = reader.Position;
        string path = Path.Combine(directory, "variables.txt");
        string[] names = File.Exists(path) ? File.ReadAllLines(path) : [];
        long? Value(string key)
        {
            int index = Array.IndexOf(names, key);
            if (index < 0 || index >= count || index != Array.LastIndexOf(names, key)) return null;
            reader.BaseStream.Position = start + index * 8L;
            return reader.ReadInt64();
        }
        var values = (Value("player_honor"), Value("player_right_to_rule"), Value("players_kingdom"));
        reader.BaseStream.Position = start + count * 8L;
        return values;
    }

    private NativeSkill[]? ReadSkills(ReadOnlySpan<byte> packed)
    {
        string path = Path.Combine(directory, "skills.txt");
        if (!File.Exists(path)) return null;
        using var file = File.OpenText(path);
        if (!int.TryParse(file.ReadLine(), out int count) || count is < 1 or > 48)
            throw new InvalidDataException("Invalid Native skill count.");
        string[] attributes = ["Strength", "Agility", "Intelligence", "Charisma"];
        var skills = new List<NativeSkill>();
        var ids = new HashSet<string>();
        for (int i = 0; i < count; i++) {
            var row = file.ReadLine()?.Split((char[]?)null, 5, StringSplitOptions.RemoveEmptyEntries);
            if (row == null || row.Length < 4 || !row[0].StartsWith("skl_", StringComparison.Ordinal) ||
                !ids.Add(row[0]) || !int.TryParse(row[2], out int flags))
                throw new InvalidDataException($"Invalid Native skill definition {i}.");
            if ((flags & 0x100) != 0) continue; // Reserved entries still consume a nibble.
            int level = (packed[i / 2] >> (4 * (i % 2))) & 15;
            skills.Add(new NativeSkill(i, row[0], row[1].Replace('_', ' '), attributes[flags & 3], level));
        }
        return skills.ToArray();
    }

    private (long MaxHealth, long PartyLimit, int Leadership, CharacterStats Stats, ulong Flags)
        ReadPlayerStats(long? honour, long? rule)
    {
        // Native's game_get_party_companion_limit reads renown from troop slot 7.
        const int renownSlot = 7;
        int slots = reader.Count("player slot", 8);
        long? renown = null;
        if (slots > renownSlot) {
            reader.Skip(renownSlot * 8);
            renown = reader.ReadInt64();
            slots -= renownSlot + 1;
        }
        reader.Skip(slots * 8L);
        int strength = reader.ReadInt32();
        int agility = reader.ReadInt32(), intelligence = reader.ReadInt32();
        int charisma = reader.ReadInt32();
        var proficiencies = new float[7];
        for (int i = 0; i < proficiencies.Length; i++) {
            proficiencies[i] = reader.ReadSingle();
            if (!float.IsFinite(proficiencies[i]))
                throw new InvalidDataException($"Invalid proficiency at byte {reader.Position - 4}");
        }

        // Native skills.txt IDs 1 and 36. Each byte stores the lower ID first.
        Span<byte> skills = stackalloc byte[24];
        reader.BaseStream.ReadExactly(skills);
        int leadership = skills[0] >> 4;
        int ironflesh = skills[18] & 0x0f;
        long maxHealth = 35L + strength + 2 * ironflesh;
        long partyLimit = 30L + charisma + 5 * leadership + renown.GetValueOrDefault() / 25;
        if (maxHealth <= 0 || partyLimit <= 0)
            throw new InvalidDataException("Invalid Native player attributes");
        ReadNotes();
        ulong flags = reader.ReadUInt64();
        reader.Skip(4); // Site.
        int skillPoints = reader.ReadInt32(), attributePoints = reader.ReadInt32();
        int proficiencyPoints = reader.ReadInt32();
        var stats = new CharacterStats(strength, agility, intelligence, charisma,
            attributePoints, skillPoints, proficiencyPoints, renown, honour, rule,
            ReadSkills(skills), proficiencies);
        return (maxHealth, partyLimit, leadership, stats, flags);
    }

    private static int WeeklyWage(WageGroup group, int level, ulong flags, int leadership)
    {
        if (group == WageGroup.Unpaid)
            return 0;
        if (level < 0)
            throw new InvalidDataException("Invalid troop level for weekly wages");

        // Preserve game_get_troop_wage's integer divisions before multiplying by stack size.
        checked {
            long wage = (level + 3L) * (level + 3L) / 25;
            if (group != WageGroup.Companion && (flags & Mounted) != 0)
                wage = wage * 5 / 3;
            if (group == WageGroup.Mercenary)
                wage = wage * 3 / 2;
            if (group == WageGroup.Companion)
                wage *= 2;
            wage = wage * (100 - 5 * leadership) / 100;
            return (int)Math.Max(1, wage);
        }
    }

    private Player ReadTroops(Troop[] troops, TroopStack[] stacks, long? honour, long? rule)
    {
        int count = TableCount("troops", troops.Length);
        var members = stacks.Where(stack => !stack.IsPrisoner).ToLookup(stack => stack.TroopId);
        Player? player = null;
        var (maxHealth, partyLimit, leadership, stats, playerFlags) = ReadPlayerStats(honour, rule);
        for (int i = 0; i < count; i++) {
            ulong flags = playerFlags;
            string? origin = troops[i].IsHero ? Origin(troops[i].Id) : null;
            long[] slots = [];
            if (i != 0) {
                if (origin == null) SkipSlots();
                else slots = ReadSlots(151);
                reader.Skip(4 * 4 + 7 * 4 + 24); // Attributes, proficiencies and packed skills.
                ReadNotes();
                flags = reader.ReadUInt64();
                reader.Skip(4 * 4); // Site and unspent points.
            }
            int level = reader.ReadInt32();
            if (i == 0 && level < 0) throw new InvalidDataException("Negative player troop level.");
            foreach (var stack in members[i])
                stack.WeeklyWagePerTroop = WeeklyWage(troops[i].Group, level, flags, leadership);
            if ((flags & Hero) != 0) {
                long offset = reader.Position;
                uint gold = reader.ReadUInt32();
                int experience = reader.ReadInt32();
                float health = reader.ReadSingle();
                if (i == 0) {
                    if (!float.IsFinite(health))
                        throw new InvalidDataException($"Invalid player health at byte {reader.Position - 4}");
                    player = new Player(level, gold, offset, experience, health, maxHealth, partyLimit, stats);
                }
                int faction = reader.ReadInt32();
                if (i == 0) {
                    for (int slot = 0; slot < 96; slot++)
                        pack.Add((reader.ReadInt32(), reader.ReadUInt32()));
                } else reader.Skip(96 * 8);
                reader.Skip(10 * 8 + 4 * 8); // Equipment and face.
                string name = troops[i].Name;
                if (reader.ReadBoolean()) {
                    name = reader.Text();
                    SkipText();
                }
                if (origin != null) RecordNoble(i, troops[i], origin, slots, name, faction, honour);
            }
            reader.Skip(4); // Troop class.
        }
        return player ?? throw new InvalidDataException("Player troop lacks the hero inventory flag");
    }
}
