using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;

const string usage = """
    Chronicle <slot.sav> [--native <Modules/Native>]
    Chronicle [--db PROFILE] import <slot.sav> --native <Modules/Native> --campaign LABEL [--after ID | --root]
    Chronicle [--db PROFILE] reprocess <slot.sav> --native <Modules/Native> --campaign LABEL
    Chronicle [--db PROFILE] campaigns
    Chronicle [--db PROFILE] snapshots LABEL
    Chronicle [--db PROFILE] summary LABEL [--tip ID]
    Chronicle [--db PROFILE] history LABEL [--tip ID]
    Chronicle [--db PROFILE] compare FROM_ID TO_ID
    """;

try {
    if (args is ["--help" or "-h"]) {
        Console.WriteLine(usage);
        return 0;
    }
    object result;
    if (args is [_, "--native", _] || args is [not ("campaigns" or "import" or "reprocess" or "snapshots" or "summary" or "history" or "compare")]) {
        result = SaveParser.Read(args[0], args.ElementAtOrDefault(2));
    } else {
        string? profile = null;
        if (args is ["--db", var name, ..]) {
            profile = name;
            args = args[2..];
        }
        using var store = new HistoryStore(profile);
        var history = new CampaignHistory(store);
        switch (args) {
            case ["import" or "reprocess", var path, "--native", var native, "--campaign", var label, .. var branch]:
                bool reprocess = args[0] == "reprocess";
                if (reprocess && branch.Length != 0) throw new ArgumentException(usage);
                long? parent = branch switch {
                    [] or ["--root"] => null,
                    ["--after", var id] => SnapshotId(id),
                    _ => throw new ArgumentException(usage)
                };
                var save = SaveParser.Read(path, native, out var hash);
                result = store.Import(label, save, hash, parent, branch is ["--root"], reprocessOnly: reprocess);
                break;
            case ["campaigns"]:
                result = store.Campaigns();
                break;
            case ["snapshots", var campaign]:
                result = store.Snapshots(campaign);
                break;
            case ["summary" or "history", var group, .. var selection]:
                long? tip = selection switch {
                    [] => null,
                    ["--tip", var id] => SnapshotId(id),
                    _ => throw new ArgumentException(usage)
                };
                result = args[0] == "summary" ? history.Summary(group, tip) : history.History(group, tip);
                break;
            case ["compare", var from, var to]:
                result = history.Compare(SnapshotId(from), SnapshotId(to));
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
