using System.Text.Json;
using System.Text.Json.Serialization;

if (args.Length != 1 && (args.Length != 3 || args[1] != "--native")) {
    Console.Error.WriteLine("Usage: Chronicle <slot.sav> [--native <Modules/Native>]");
    return 2;
}
try {
    var save = SaveParser.Read(args[0], args.ElementAtOrDefault(2));
    Console.WriteLine(JsonSerializer.Serialize(save, new JsonSerializerOptions {
        WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    }));
    return 0;
}
catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or OverflowException) {
    Console.Error.WriteLine($"Cannot read save: {e.Message}");
    return 1;
}
