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
    Chronicle [--db PROFILE] realm LABEL [--tip ID]
    Chronicle [--db PROFILE] settlements LABEL [--tip ID] [--place CODE]
    Chronicle [--db PROFILE] nobility LABEL [--tip ID] [--troop ID]
    Chronicle [--db PROFILE] history LABEL [--tip ID]
    Chronicle [--db PROFILE] compare FROM_ID TO_ID

    Copyright (C) 2026 Warband Chronicle contributors
    You may modify and redistribute this program under GNU GPL version 3 only.
    This program comes without warranty. See LICENSE for the full terms.
    """;

try {
    if (args is ["--help" or "-h"]) {
        Console.WriteLine(usage);
        return 0;
    }
    object result;
    if (args is [_, "--native", _] || args is [not ("campaigns" or "import" or "reprocess" or "snapshots" or "summary" or "history" or "compare" or "nobility" or "realm" or "settlements")]) {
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
            case ["settlements", var region, .. var filters]:
                long? end = null;
                if (filters is ["--tip", var chosen, ..]) {
                    end = SnapshotId(chosen);
                    filters = filters[2..];
                }
                long at = CampaignHistory.Lineage(store.Snapshots(region), end)[^1];
                if (filters is ["--place", var place]) {
                    var visits = store.SettlementHistory(at, place);
                    if (visits.All(v => v.Place == null)) throw new ArgumentException("No such settlement on this timeline.");
                    result = visits;
                } else if (filters.Length == 0) {
                    var transfers = store.Get(at).Transfers;
                    result = new { snapshotId = at, recorded = transfers != null, transfers, settlements = store.SettlementsAt(at) };
                } else throw new ArgumentException(usage);
                break;
            case ["nobility", var realm, .. var options]:
                long? endpoint = null;
                if (options is ["--tip", var snapshot, ..]) {
                    endpoint = SnapshotId(snapshot);
                    options = options[2..];
                }
                long selected = CampaignHistory.Lineage(store.Snapshots(realm), endpoint)[^1];
                var register = store.DirectoryAt(selected);
                if (options is ["--troop", var key] && int.TryParse(key, out var troop)) {
                    var row = register.Rows.Find(r => r.Noble.TroopId == troop)
                        ?? throw new ArgumentException("No such noble at this snapshot.");
                    result = new { row, history = store.HistoryOf(selected, troop, row.Noble.Id) };
                } else if (options.Length == 0) result = register;
                else throw new ArgumentException(usage);
                break;
            case ["summary" or "history" or "realm", var group, .. var selection]:
                long? tip = selection switch {
                    [] => null,
                    ["--tip", var id] => SnapshotId(id),
                    _ => throw new ArgumentException(usage)
                };
                if (args[0] == "realm") {
                    long snapshotId = CampaignHistory.Lineage(store.Snapshots(group), tip)[^1];
                    result = new { snapshotId, current = store.GetRealm(snapshotId), history = store.PoliticalHistory(snapshotId) };
                    break;
                }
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
