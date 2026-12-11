using System.Text.Json;
using System.Text.Json.Serialization;

if (args.Length != 1 && (args.Length != 3 || args[1] != "--native")) {
    Console.Error.WriteLine("Usage: Chronicle <slot.sav> [--native <Modules/Native>]");
    return 2;
}
try {
    using var stream = new FileStream(args[0], FileMode.Open, FileAccess.Read, FileShare.Read);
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
    reader.Skip(7 * 4 + 8);
    var calendar = new { hour = Int(), day = Int(), week = Int(), month = Int(), year = Int() };
    reader.Skip(5 * 4);
    reader.Text(1 << 20);
    // One flag and ten integers through party_creation_max_random_value.
    reader.Skip(1 + 10 * 4);
    string log = reader.Text(4 << 20);
    object? native = null;
    if (args.Length == 3) {
        if (version != 1174 || module != 0)
            throw new InvalidDataException("Native mode requires game version 1174 and module version 0");
        native = new NativeReader(reader, args[2]).Read(player, level, date, ticks);
    }
    Console.WriteLine(JsonSerializer.Serialize(new {
        scope = native is null ? "Unverified prefix only" : "Native 1.174 campaign",
        signature, version, module, slot, player, level,
        rawDate = date, rawGameTime = ticks, rawCalendar = calendar, log,
        native, bytesParsed = stream.Position, fileBytes = stream.Length
    }, new JsonSerializerOptions {
        WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    }));
    return 0;
}
catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or OverflowException) {
    Console.Error.WriteLine($"Cannot read save: {e.Message}");
    return 1;
}
