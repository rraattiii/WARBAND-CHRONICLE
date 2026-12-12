sealed partial class NativeReader
{
    readonly List<Faction> factions = [];
    readonly List<Noble> nobles = [];
    readonly Dictionary<long, string> centers = [];
    readonly Dictionary<(long Party, int Troop), string> leaders = [], prisoners = [];

    private static string? Origin(string id)
    {
        static bool Number(string token) => int.TryParse(token, out var n) && n > 0;
        return id.Split('_') switch {
            ["trp", "kingdom", var n, "lord"] when Number(n) => "lord",
            ["trp", "knight", var k, var n] when Number(k) && Number(n) => "lord",
            ["trp", "kingdom", var n, "pretender"] when Number(n) => "claimant",
            ["trp", var n] when n.StartsWith("npc", StringComparison.Ordinal) && Number(n[3..]) => "companion",
            _ => null
        };
    }

    // Slots are a counted int64 array. An absent slot carries no observed value.
    long[] ReadSlots(int limit)
    {
        int count = reader.Count("slot", 8);
        var values = new long[Math.Min(limit, count)];
        for (int j = 0; j < values.Length; j++) values[j] = reader.ReadInt64();
        reader.Skip(8L * (count - values.Length));
        return values;
    }

    static long? Slot(long[] values, int i) => i < values.Length ? values[i] : null;

    // Party references in troop slots use the runtime ID, not the raw array index.
    void PartyMember(int party, string name, int troop, bool captive, bool first)
    {
        if (captive) prisoners[(party, troop)] = name;
        else if (first) leaders[(party, troop)] = name;
    }

    GarrisonStack[]? ReadPartyMembers(int runtime, string name, Troop[] troops, bool center)
    {
        int count = reader.Count("party stack", 16);
        GarrisonStack[]? roster = center ? new GarrisonStack[count] : null;
        for (int j = 0; j < count; j++) {
            int troop = reader.ReadInt32(), quantity = reader.ReadInt32();
            int wounded = reader.ReadInt32();
            int flags = reader.ReadInt32();
            if (roster != null) {
                if ((uint)troop >= troops.Length || quantity < 0 || wounded < 0 || wounded > quantity)
                    roster = null; // An incomplete roll cannot establish a total.
                else roster[j] = new(troops[troop].Id, troops[troop].Name, quantity, wounded, (flags & Prisoner) != 0);
            }
            if ((uint)troop < troops.Length && troops[troop].IsHero && quantity > 0)
                PartyMember(runtime, name, troop, (flags & Prisoner) != 0, j == 0);
        }
        return roster;
    }

    void RecordNoble(int i, Troop troop, string origin, long[] slots, string name, int faction, long? honour)
    {
        long? occupation = Slot(slots, 2);
        if (origin == "companion" && occupation != 2) return;
        var realm = (uint)faction < factions.Count ? factions[faction] : null;
        bool? ruler = realm?.State is null || realm.Leader is null ? null :
            realm.State == 0 && realm.Leader == i;
        long? prison = Slot(slots, 8), led = Slot(slots, 10), center = Slot(slots, 12);
        string? party = null;
        bool? captive = null;
        if (prison == -1) {
            captive = false;
            if (led > 0) leaders.TryGetValue((led.Value, i), out party);
        } else if (prison >= 0 && prisoners.TryGetValue((prison.Value, i), out party)) {
            captive = true;
        }
        string? town = null;
        if (origin == "claimant" && occupation == 9 && center > 0)
            centers.TryGetValue(center.Value, out town);
        long? raw = Slot(slots, 22), reputation = Slot(slots, 52);
        nobles.Add(new(i, troop.Id, string.IsNullOrWhiteSpace(name) ? troop.Name : name, origin,
            realm == null ? null : faction, realm?.Name, ruler, occupation, Slot(slots, 7),
            Slot(slots, 150), raw, reputation, Noble.Effective(raw, reputation, honour), captive, party, town));
    }
}
