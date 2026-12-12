using System.Text.Json;
using Microsoft.Data.Sqlite;

record SnapshotInfo(long Id, string Campaign, long? ParentId, string Sha256, string ImportedUtc,
                    long GameTicks, string CampaignDate, string CampaignTime, string Player,
                    int Level, int Experience, float Health, long MaxHealth, long Gold,
                    long PartyLimit, long MemberCount, long PrisonerCount, long WeeklyWages, float Morale);

record Snapshot(SnapshotInfo Info, TroopStack[] Stacks, Quest[] QuestStates, CharacterStats? Character, RealmChange[]? Politics,
                Transfer[]? Transfers = null, Provisions? Stores = null, string? Note = null);
record CampaignInfo(long Id, string Campaign, long SnapshotCount);
record ImportResult(bool Imported, long SnapshotId, string Campaign, long? ParentId, string Sha256,
                    bool? CharacterUpdated = null, bool? NoblesUpdated = null, bool? RealmUpdated = null, bool? SettlementsUpdated = null, bool? StoresUpdated = null);

sealed partial class HistoryStore : IDisposable
{
    // Persist the saved flags and indexed notes. Recompute display properties from those facts.
    private static readonly JsonSerializerOptions Storage = new() { IgnoreReadOnlyProperties = true };
    private readonly SqliteConnection db;

    public HistoryStore(string? profile)
    {
        if (profile is not null && (profile.Length is < 1 or > 64 ||
            profile.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_')))
            throw new ArgumentException("Use 1-64 letters, digits, hyphens or underscores for --db.");
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(local))
            throw new IOException("Local application data directory is unavailable.");
        string directory = Path.Combine(local, "Warband Chronicle");
        Directory.CreateDirectory(directory);
        string file = profile is null ? "history.db" : $"history-{profile}.db";
        db = new SqliteConnection(new SqliteConnectionStringBuilder {
            DataSource = Path.Combine(directory, file), ForeignKeys = true,
            Pooling = false, DefaultTimeout = 5
        }.ToString());
        try {
            db.Open();
            Initialize();
        } catch {
            db.Dispose();
            throw;
        }
    }

    public void Dispose() => db.Dispose();

    private SqliteCommand Command(string sql, SqliteTransaction? transaction = null)
    {
        var command = db.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        return command;
    }

    private void Initialize()
    {
        // Ordinary reads should not take a write reservation. Check again under
        // the migration lock so concurrent initializers still see the final schema.
        using (var probe = Command("PRAGMA user_version"))
            if (probe.ExecuteScalar() is 6L) return;
        using var tx = db.BeginTransaction();
        using var version = Command("PRAGMA user_version", tx);
        switch ((long)version.ExecuteScalar()!) {
            case 0:
                using (var schema = Command("""
                    CREATE TABLE campaigns (
                        id INTEGER PRIMARY KEY,
                        label TEXT NOT NULL UNIQUE
                    );
                    CREATE TABLE snapshots (
                        id INTEGER PRIMARY KEY,
                        campaign_id INTEGER NOT NULL REFERENCES campaigns(id),
                        parent_id INTEGER,
                        sha256 TEXT NOT NULL CHECK(length(sha256) = 64),
                        imported_utc TEXT NOT NULL,
                        game_ticks INTEGER NOT NULL CHECK(game_ticks >= 0),
                        game_date TEXT NOT NULL, game_time TEXT NOT NULL,
                        player TEXT NOT NULL, level INTEGER NOT NULL, experience INTEGER NOT NULL,
                        health REAL NOT NULL, max_health INTEGER NOT NULL, gold INTEGER NOT NULL,
                        party_limit INTEGER NOT NULL, member_count INTEGER NOT NULL,
                        prisoner_count INTEGER NOT NULL, weekly_wages INTEGER NOT NULL, morale REAL NOT NULL,
                        stacks TEXT NOT NULL, quests TEXT NOT NULL,
                        UNIQUE(campaign_id, sha256),
                        UNIQUE(campaign_id, id),
                        FOREIGN KEY(campaign_id, parent_id) REFERENCES snapshots(campaign_id, id),
                        CHECK(parent_id IS NULL OR parent_id < id)
                    );
                    CREATE INDEX by_game_time ON snapshots(campaign_id, game_ticks, id);
                    PRAGMA user_version = 1;
                    """, tx))
                    schema.ExecuteNonQuery();
                goto case 1;
            case 1:
                using (var migration = Command("""
                    ALTER TABLE snapshots ADD COLUMN character_json TEXT;
                    PRAGMA user_version = 2;
                    """, tx))
                    migration.ExecuteNonQuery();
                goto case 2;
            case 2:
                using (var migration = Command(NobilitySchema, tx))
                    migration.ExecuteNonQuery();
                goto case 3;
            case 3:
                using (var migration = Command(RealmSchema, tx))
                    migration.ExecuteNonQuery();
                goto case 4;
            case 4:
                using (var migration = Command(SettlementSchema, tx))
                    migration.ExecuteNonQuery();
                goto case 5;
            case 5:
                using (var migration = Command("""
                    ALTER TABLE snapshots ADD COLUMN provisions TEXT;
                    ALTER TABLE snapshots ADD COLUMN signature_key TEXT;
                    ALTER TABLE snapshots ADD COLUMN note TEXT;
                    ALTER TABLE campaigns ADD COLUMN archived INTEGER NOT NULL DEFAULT 0;
                    PRAGMA user_version = 6;
                    """, tx)) migration.ExecuteNonQuery();
                goto case 6;
            case 6:
                break;
            default:
                throw new InvalidDataException("Unsupported history database version. No changes made.");
        }
        tx.Commit();
    }

    public ImportResult Import(string label, ParsedSave save, string sha256, long? parent, bool root,
                               bool newCampaign = false, bool reprocessOnly = false, string? recordingKey = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        var state = save.Native ?? throw new InvalidDataException("Import requires a complete Native save.");
        long ticks = checked((long)save.RawGameTime);
        using var tx = db.BeginTransaction(deferred: false);
        using var create = Command("INSERT INTO campaigns(label) VALUES ($label) ON CONFLICT(label) DO NOTHING", tx);
        create.Parameters.AddWithValue("$label", label);
        bool first = create.ExecuteNonQuery() == 1;
        if (recordingKey != null && first) throw new InvalidOperationException("Campaign changed.");
        if (newCampaign && !first)
            throw new ArgumentException("That campaign label already exists. Choose a different label.");

        using var lookup = Command("SELECT id FROM campaigns WHERE label = $label", tx);
        lookup.Parameters.AddWithValue("$label", label);
        long campaign = (long)lookup.ExecuteScalar()!;

        using var duplicate = Command("SELECT id FROM snapshots WHERE campaign_id = $campaign AND sha256 = $hash", tx);
        duplicate.Parameters.AddWithValue("$campaign", campaign);
        duplicate.Parameters.AddWithValue("$hash", sha256);
        if (duplicate.ExecuteScalar() is long existing) {
            bool updated = FillCharacter(existing, state.Character, tx);
            bool noblesUpdated = FillNobles(existing, state.Nobles, tx);
            bool realmUpdated = FillRealm(existing, state.Realm, tx);
            bool placesUpdated = FillSettlements(existing, state.Settlements, tx);
            bool storesUpdated = FillStores(existing, save, tx);
            tx.Commit();
            return new ImportResult(false, existing, label, null, sha256, updated ? true : null, noblesUpdated ? true : null,
                realmUpdated ? true : null, placesUpdated ? true : null, storesUpdated ? true : null);
        }
        if (reprocessOnly)
            throw new ArgumentException("No matching SHA-256 in this campaign. Nothing was imported.");

        if (recordingKey != null) {
            if (parent == null || save.SignatureKey != recordingKey || RecordingTip(campaign, recordingKey, tx) is not {} tip ||
                tip.Id != parent || ticks <= tip.Ticks) throw new InvalidOperationException("Review required.");
        }

        // An explicit parent is the only evidence of ancestry. A paused clock can repeat.
        if (parent.HasValue) {
            using var previous = Command("SELECT game_ticks FROM snapshots WHERE campaign_id = $campaign AND id = $id", tx);
            previous.Parameters.AddWithValue("$campaign", campaign);
            previous.Parameters.AddWithValue("$id", parent.Value);
            if (previous.ExecuteScalar() is not long previousTicks)
                throw new ArgumentException("Parent snapshot does not belong to this campaign.");
            if (ticks < previousTicks)
                throw new ArgumentException("Save predates its parent. Use an earlier --after ID or --root.");
        } else if (!first && !root) {
            throw new ArgumentException("Choose --after ID to continue a branch or --root for an independent timeline.");
        }

        using var insert = Command("""
            INSERT INTO snapshots (
                campaign_id, parent_id, sha256, imported_utc, game_ticks, game_date, game_time,
                player, level, experience, health, max_health, gold, party_limit,
                member_count, prisoner_count, weekly_wages, morale, stacks, quests, character_json
            ) VALUES (
                $campaign, $parent, $hash, $utc, $ticks, $date, $time,
                $player, $level, $xp, $health, $max, $gold, $limit,
                $members, $prisoners, $wages, $morale, $stacks, $quests, $character
            ) RETURNING id
            """, tx);
        void Bind(string key, object? value) => insert.Parameters.AddWithValue(key, value ?? DBNull.Value);
        Bind("$campaign", campaign);
        Bind("$parent", parent);
        Bind("$hash", sha256);
        Bind("$utc", DateTime.UtcNow.ToString("O"));
        Bind("$ticks", ticks);
        Bind("$date", state.CampaignDate);
        Bind("$time", state.CampaignTime);
        Bind("$player", save.Player);
        Bind("$level", save.Level);
        Bind("$xp", state.Experience);
        Bind("$health", state.Health);
        Bind("$max", state.MaxHealth);
        Bind("$gold", (long)state.Gold);
        Bind("$limit", state.PartyLimit);
        Bind("$members", state.MemberCount);
        Bind("$prisoners", state.PrisonerCount);
        Bind("$wages", state.WeeklyWages);
        Bind("$morale", state.Morale);
        Bind("$stacks", JsonSerializer.Serialize(state.Stacks, Storage));
        Bind("$quests", JsonSerializer.Serialize(state.QuestStates, Storage));
        Bind("$character", JsonSerializer.Serialize(state.Character, Storage));
        long id = (long)insert.ExecuteScalar()!;
        FillStores(id, save, tx);
        FillNobles(id, state.Nobles, tx);
        FillRealm(id, state.Realm, tx);
        FillSettlements(id, state.Settlements, tx);
        tx.Commit();
        return new ImportResult(true, id, label, parent, sha256);
    }

    // Called only after an exact campaign + SHA-256 match, inside the import transaction.
    // Preserve existing facts even if optional module tables have since changed.
    private bool FillStores(long id, ParsedSave save, SqliteTransaction tx)
    {
        using var cmd = Command("""
            UPDATE snapshots SET provisions=coalesce(provisions,$food),signature_key=coalesce(signature_key,$key)
            WHERE id=$id AND ((provisions IS NULL AND $food IS NOT NULL) OR
                              (signature_key IS NULL AND $key IS NOT NULL))
            """, tx);
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$food", save.Native?.Stores is {} food ?
            JsonSerializer.Serialize(food, Storage) : DBNull.Value);
        cmd.Parameters.AddWithValue("$key", (object?)save.SignatureKey ?? DBNull.Value);
        return cmd.ExecuteNonQuery() == 1;
    }

    private bool FillCharacter(long id, CharacterStats parsed, SqliteTransaction tx)
    {
        using var read = Command("SELECT character_json FROM snapshots WHERE id = $id", tx);
        read.Parameters.AddWithValue("$id", id);
        if (read.ExecuteScalar() is string json) {
            var old = JsonSerializer.Deserialize<CharacterStats>(json, Storage)
                ?? throw new InvalidDataException("Invalid stored character data.");
            parsed = old with {
                Skills = old.Skills ?? parsed.Skills,
                Honour = old.Honour ?? parsed.Honour,
                RightToRule = old.RightToRule ?? parsed.RightToRule
            };
            if (parsed == old) return false;
        }
        using var update = Command("UPDATE snapshots SET character_json = $value WHERE id = $id", tx);
        update.Parameters.AddWithValue("$id", id);
        update.Parameters.AddWithValue("$value", JsonSerializer.Serialize(parsed, Storage));
        return update.ExecuteNonQuery() == 1;
    }

    public List<CampaignInfo> Campaigns()
    {
        using var cmd = Command("""
            SELECT c.id, c.label, count(*)
            FROM campaigns c JOIN snapshots s ON c.id = s.campaign_id
            GROUP BY c.id ORDER BY c.id
            """);
        using var rows = cmd.ExecuteReader();
        var campaigns = new List<CampaignInfo>();
        while (rows.Read())
            campaigns.Add(new CampaignInfo(rows.GetInt64(0), rows.GetString(1), rows.GetInt64(2)));
        return campaigns;
    }

    private const string Columns = """
        s.id, c.label, s.parent_id, s.sha256, s.imported_utc, s.game_ticks, s.game_date, s.game_time,
        s.player, s.level, s.experience, s.health, s.max_health, s.gold, s.party_limit,
        s.member_count, s.prisoner_count, s.weekly_wages, s.morale
        """;

    private static SnapshotInfo Info(SqliteDataReader row) => new(
        row.GetInt64(0), row.GetString(1), row.IsDBNull(2) ? null : row.GetInt64(2),
        row.GetString(3), row.GetString(4), row.GetInt64(5), row.GetString(6), row.GetString(7),
        row.GetString(8), row.GetInt32(9), row.GetInt32(10), row.GetFloat(11), row.GetInt64(12),
        row.GetInt64(13), row.GetInt64(14), row.GetInt64(15), row.GetInt64(16), row.GetInt64(17), row.GetFloat(18));

    public List<SnapshotInfo> Snapshots(string label)
    {
        using var cmd = Command($"""
            SELECT {Columns} FROM snapshots s JOIN campaigns c ON c.id = s.campaign_id
            WHERE c.label = $label ORDER BY s.game_ticks, s.id
            """);
        cmd.Parameters.AddWithValue("$label", label);
        using var rows = cmd.ExecuteReader();
        var list = new List<SnapshotInfo>();
        while (rows.Read())
            list.Add(Info(rows));
        if (list.Count == 0)
            throw new ArgumentException("Unknown campaign. Check the campaigns list.");
        return list;
    }

    public Snapshot Get(long id)
    {
        using var cmd = Command($"""
            SELECT {Columns}, s.stacks, s.quests, s.character_json, s.realm_changes, s.transfers, s.provisions, s.note
            FROM snapshots s JOIN campaigns c ON c.id = s.campaign_id WHERE s.id = $id
            """);
        cmd.Parameters.AddWithValue("$id", id);
        using var row = cmd.ExecuteReader();
        if (!row.Read())
            throw new ArgumentException($"Unknown snapshot {id}.");
        return new Snapshot(Info(row),
            JsonSerializer.Deserialize<TroopStack[]>(row.GetString(19), Storage) ?? throw new InvalidDataException("Missing roster."),
            JsonSerializer.Deserialize<Quest[]>(row.GetString(20), Storage) ?? throw new InvalidDataException("Missing quests."),
            row.IsDBNull(21) ? null : JsonSerializer.Deserialize<CharacterStats>(row.GetString(21), Storage),
            row.IsDBNull(22) ? null : JsonSerializer.Deserialize<RealmChange[]>(row.GetString(22), Storage),
            row.IsDBNull(23) ? null : JsonSerializer.Deserialize<Transfer[]>(row.GetString(23), Storage),
            row.IsDBNull(24) ? null : JsonSerializer.Deserialize<Provisions>(row.GetString(24), Storage),
            row.IsDBNull(25) ? null : row.GetString(25));
    }
}
