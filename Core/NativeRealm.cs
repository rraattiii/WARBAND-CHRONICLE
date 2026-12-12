sealed partial class NativeReader
{
    // Factions are indexed by module order. The preceding record's relation count
    // can share a line with the next fac_ token in compiled factions.txt.
    string[] FactionCodes(int count)
    {
        var keys = new List<string>();
        foreach (string line in File.ReadLines(Path.Combine(directory, "factions.txt")).Skip(2)) {
            var tokens = line.Split((char[]?)null, 3, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) continue;
            int key = int.TryParse(tokens[0], out _) ? 1 : 0;
            if (tokens.Length > key && tokens[key].StartsWith("fac_", StringComparison.Ordinal))
                keys.Add(tokens[key]);
        }
        if (keys.Count != count || keys.Distinct().Count() != count)
            throw new InvalidDataException("Incomplete or duplicate Native faction identifiers.");
        return keys.ToArray();
    }

    sealed record Faction(string Code, string Name, bool Renamed, uint Colour, long[] Slots, float?[] Relations)
    {
        public long? Leader => Slot(Slots, 11);
        public long? State => Slot(Slots, 21);
    }

    void ReadFaction(string code, int count)
    {
        long[] slots = ReadSlots(130 + count);
        var relations = new float?[count];
        for (int i = 0; i < count; i++) {
            float value = reader.ReadSingle();
            relations[i] = float.IsFinite(value) ? value : null;
        }
        string name = reader.Text();
        bool renamed = reader.ReadBoolean();
        uint colour = reader.ReadUInt32();
        reader.Skip(4);
        ReadNotes();
        factions.Add(new(code, name, renamed, colour, slots, relations));
    }

    RealmState Realm(string player, long? membership)
    {
        int begin = factions.FindIndex(f => f.Code == Kingdom.Supporters);
        int end = factions.FindIndex(f => f.Code == "fac_kingdoms_end");
        var kingdoms = new List<Kingdom>();
        for (int id = 0; id < factions.Count; id++) {
            var f = factions[id];
            if (f.Code != Kingdom.Supporters && !(f.Code.StartsWith("fac_kingdom_", StringComparison.Ordinal)
                && int.TryParse(f.Code["fac_kingdom_".Length..], out int n) && n > 0)) continue;
            if ((begin >= 0 && id < begin) || (end >= 0 && id >= end)) continue;
            kingdoms.Add(new(id, f.Code, f.Name, f.Colour, f.Renamed, f.State, f.Leader, Slot(f.Slots, 8)));
        }
        DiplomaticSide Side(int from, int to)
        {
            var f = factions[from];
            int index = to - begin;
            long? Timer(int start) => begin >= 0 && index is >= 0 and < 10 ? Slot(f.Slots, start + index) : null;
            return new(f.Relations[to], Timer(120), Timer(130));
        }
        var pairs = new List<DiplomaticPair>();
        foreach (var a in kingdoms)
            foreach (var b in kingdoms.Where(b => b.Id > a.Id))
                pairs.Add(new(a.Id, b.Id, Side(a.Id, b.Id), Side(b.Id, a.Id), a.Active == true && b.Active == true));

        int? affiliation = membership == 0 || kingdoms.Any(k => k.Id == membership) ? (int?)membership : null;
        var members = nobles.Where(n => n.FactionId.HasValue)
            .Select(n => new RealmMember(n.TroopId, n.Id, n.Name, n.FactionId!.Value, n.Active)).ToArray();
        return new(affiliation, player, kingdoms.ToArray(), pairs.ToArray(), members);
    }
}
