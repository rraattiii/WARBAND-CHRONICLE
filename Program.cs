using System.Text;
using System.Text.Json;

if (args.Length != 1) {
    Console.Error.WriteLine("Usage: Chronicle <slot.sav>");
    return 2;
}
try {
    using var stream = new FileStream(args[0], FileMode.Open, FileAccess.Read, FileShare.Read);
    using var reader = new BinaryReader(stream);
    int Int() => reader.ReadInt32();
    string Text(int limit) {
        int count = Int();
        if (count < 0 || count > limit || count > stream.Length - stream.Position)
            throw new InvalidDataException($"Invalid string length at byte {stream.Position - 4}");
        var bytes = new byte[count];
        stream.ReadExactly(bytes);
        return new UTF8Encoding(false, true).GetString(bytes).TrimEnd('\0');
    }
    int signature = Int(), version = Int(), module = Int();
    if (version is < 1137 or > 1199)
        throw new InvalidDataException($"Unsupported candidate version {version}");
    string slot = Text(4096), player = Text(4096);
    int level = Int();
    float date = reader.ReadSingle();
    if (!float.IsFinite(date) || player.Length == 0)
        throw new InvalidDataException("Implausible header");
    ulong ticks = reader.ReadUInt64();
    // Seed, save mode, five difficulty/speed fields, date timer.
    stream.Seek(7 * 4 + 8, SeekOrigin.Current);
    var calendar = new { hour = Int(), day = Int(), week = Int(), month = Int(), year = Int() };
    stream.Seek(5 * 4, SeekOrigin.Current);
    Text(1 << 20);
    // One flag and ten integers through party_creation_max_random_value.
    stream.Seek(1 + 10 * 4, SeekOrigin.Current);
    string log = Text(4 << 20);
    Console.WriteLine(JsonSerializer.Serialize(new {
        scope = "Unverified prefix only", signature, version, module, slot, player, level,
        rawDate = date, rawGameTime = ticks, rawCalendar = calendar, log,
        bytesParsed = stream.Position, fileBytes = stream.Length
    }, new JsonSerializerOptions { WriteIndented = true }));
    return 0;
}
catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException) {
    Console.Error.WriteLine($"Cannot read save prefix: {e.Message}");
    return 1;
}
