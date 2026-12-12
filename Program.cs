using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;

const string usage = """
    Chronicle <slot.sav> [--native <Modules/Native>]
    Chronicle [--db PROFILE] import <slot.sav> --native <Modules/Native> --campaign LABEL [--after ID | --root]
    Chronicle [--db PROFILE] campaigns
    Chronicle [--db PROFILE] snapshots LABEL
    """;

try {
    if (args is ["--help" or "-h"]) {
        Console.WriteLine(usage);
        return 0;
    }
    object result;
    if (args is [_, "--native", _] || args is [not "campaigns" and not "import" and not "snapshots"]) {
        result = SaveParser.Read(args[0], args.ElementAtOrDefault(2));
    } else {
        string? profile = null;
        if (args is ["--db", var name, ..]) {
            profile = name;
            args = args[2..];
        }
        using var store = new HistoryStore(profile);
        switch (args) {
            case ["import", var path, "--native", var native, "--campaign", var label, .. var branch]:
                long? parent = branch switch {
                    [] or ["--root"] => null,
                    ["--after", var id] => SnapshotId(id),
                    _ => throw new ArgumentException(usage)
                };
                var save = SaveParser.Read(path, native, out var hash);
                result = store.Import(label, save, hash, parent, branch is ["--root"]);
                break;
            case ["campaigns"]:
                result = store.Campaigns();
                break;
            case ["snapshots", var campaign]:
                result = store.Snapshots(campaign);
                break;
            default:
                Console.Error.WriteLine(usage);
                return 2;
        }
    }
    Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions {
        WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    }));
    return 0;
}
catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException
                          or ArgumentException or OverflowException or SqliteException or JsonException) {
    Console.Error.WriteLine($"Chronicle: {e.Message}");
    return 1;
}

static long SnapshotId(string input) =>
    long.TryParse(input, out long id) && id > 0 ? id : throw new ArgumentException("Expected a positive snapshot ID.");
