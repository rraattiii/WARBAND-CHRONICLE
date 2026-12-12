using System.Security.Cryptography;

record CalendarFields(int Hour, int Day, int Week, int Month, int Year);
record ParsedSave(string Scope, int Signature, int Version, int Module, string Slot,
                  string Player, int Level, float RawDate, ulong RawGameTime,
                  CalendarFields RawCalendar, string Log, NativeState? Native,
                  long BytesParsed, long FileBytes)
{
    internal string? SignatureKey { get; init; }
}

static class SaveParser
{
    public static ParsedSave Read(string path, string? moduleDirectory) =>
        Read(path, moduleDirectory, out _, hash: false);

    public static ParsedSave Read(string path, string? moduleDirectory, out string sha256, bool hash = true)
    {
        // Keep the same read-only handle open for the fingerprint and the entire parse.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        // Bound work before hashing or allocating any variable-length records.
        if (stream.Length > 128L * 1024 * 1024)
            throw new InvalidDataException("Save exceeds the 128 MiB read limit.");
        sha256 = hash ? Convert.ToHexString(SHA256.HashData(stream)) : "";
        stream.Position = 0;
        using var reader = new SaveReader(stream);
        int Int() => reader.ReadInt32();
        int signature = Int(), version = Int(), module = Int();
        if (signature != 0x52445257)
            throw new InvalidDataException("Missing WRDR signature at byte 0");
        if (version is < 1137 or > 1199)
            throw new InvalidDataException($"Unsupported candidate version {version}");
        string slot = reader.Text(4096), player = reader.Text(4096);
        int level = Int();
        float date = reader.ReadSingle();
        if (!float.IsFinite(date) || player.Length == 0)
            throw new InvalidDataException("Implausible header");
        ulong ticks = reader.ReadUInt64();
        // Seed, save mode, five difficulty/speed fields, date timer.
        int seed = Int();
        reader.Skip(6 * 4 + 8);
        var calendar = new CalendarFields(Int(), Int(), Int(), Int(), Int());
        reader.Skip(5 * 4);
        reader.Text(1 << 20);
        // One flag and ten integers through party_creation_max_random_value.
        reader.Skip(1 + 10 * 4);
        string log = reader.Text(4 << 20);
        NativeState? native = null;
        if (moduleDirectory is not null) {
            if (version != 1174 || module != 0)
                throw new InvalidDataException("Native mode requires game version 1174 and module version 0");
            native = new NativeReader(reader, moduleDirectory).Read(player, level, date, ticks);
        }
        return new ParsedSave(native is null ? "Unverified prefix only" : "Native 1.174 campaign",
            signature, version, module, slot, player, level, date, ticks, calendar, log,
            native, stream.Position, stream.Length) {
            // Corroboration for an explicit recording association, never an identity proof.
            SignatureKey = native == null || seed == 0 || !native.Face.Any(b => b != 0) ? null :
                Convert.ToHexString(SHA256.HashData([..BitConverter.GetBytes(seed), ..native.Face]))
        };
    }
}
