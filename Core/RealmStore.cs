using Microsoft.Data.Sqlite;
using System.Text.Json;

record PoliticalInterval(long FromId, long ToId, string From, string To, RealmChange[] Changes);

sealed partial class HistoryStore
{
    // NULL changes mark legacy snapshots. [] records a processed snapshot without
    // observed changes. Keep the small parent delta beside the journal entry.
    const string RealmSchema = """
        ALTER TABLE snapshots ADD COLUMN player_faction INTEGER;
        ALTER TABLE snapshots ADD COLUMN realm_changes TEXT;
        CREATE INDEX children ON snapshots(parent_id);
        CREATE TABLE kingdoms (
            snapshot_id INTEGER NOT NULL REFERENCES snapshots(id),
            faction_id INTEGER NOT NULL, code TEXT NOT NULL, name TEXT NOT NULL,
            colour INTEGER NOT NULL, renamed INTEGER NOT NULL, state INTEGER, leader INTEGER, marshal INTEGER,
            PRIMARY KEY(snapshot_id, faction_id), UNIQUE(snapshot_id, code)
        ) WITHOUT ROWID;
        CREATE TABLE diplomacy (
            snapshot_id INTEGER NOT NULL, a INTEGER NOT NULL, b INTEGER NOT NULL CHECK(a < b),
            ab REAL, ba REAL, truce_ab INTEGER, truce_ba INTEGER, prov_ab INTEGER, prov_ba INTEGER,
            PRIMARY KEY(snapshot_id, a, b),
            FOREIGN KEY(snapshot_id, a) REFERENCES kingdoms(snapshot_id, faction_id),
            FOREIGN KEY(snapshot_id, b) REFERENCES kingdoms(snapshot_id, faction_id)
        ) WITHOUT ROWID;
        PRAGMA user_version = 4;
        """;

    bool FillRealm(long id, RealmState realm, SqliteTransaction tx)
    {
        using var check = Command("SELECT realm_changes, player_faction FROM snapshots WHERE id = $id", tx);
        check.Parameters.AddWithValue("$id", id);
        bool initial;
        using (var row = check.ExecuteReader()) {
            row.Read();
            initial = row.IsDBNull(0);
            if (!initial && (!row.IsDBNull(1) || realm.PlayerFaction == null)) return false;
        }
        if (initial) {
            void InsertRows(string table, IEnumerable<object?[]> rows)
            {
                using var insert = Command($"INSERT INTO {table} VALUES ($id,$a,$b,$c,$d,$e,$f,$g,$h)", tx);
                insert.Parameters.AddWithValue("$id", id);
                foreach (char key in "abcdefgh") insert.Parameters.AddWithValue("$" + key, DBNull.Value);
                insert.Prepare();
                foreach (var values in rows) {
                    for (int i = 0; i < values.Length; i++) insert.Parameters[i+1].Value = values[i] ?? DBNull.Value;
                    insert.ExecuteNonQuery();
                }
            }
            InsertRows("kingdoms", realm.Kingdoms.Select(k => new object?[] {
                k.Id, k.Code, k.Name, (long)k.Colour, k.Renamed, k.State, k.Leader, k.Marshal }));
            InsertRows("diplomacy", realm.Pairs.Select(p => new object?[] {
                p.A, p.B, p.Forward.Relation, p.Reverse.Relation, p.Forward.TruceDays, p.Reverse.TruceDays,
                p.Forward.ProvocationDays, p.Reverse.ProvocationDays }));
        }
        using var mark = Command("UPDATE snapshots SET player_faction = $player, realm_changes = '[]' WHERE id = $id", tx);
        mark.Parameters.AddWithValue("$id", id);
        mark.Parameters.AddWithValue("$player", (object?)realm.PlayerFaction ?? DBNull.Value);
        mark.ExecuteNonQuery();

        // Late exact-match enrichment can supply either endpoint of an edge.
        using var edges = Command("""
            SELECT p.id, s.id, s.game_ticks - p.game_ticks
            FROM snapshots s JOIN snapshots p ON p.id = s.parent_id
            WHERE (s.id = $id OR s.parent_id = $id)
              AND s.realm_changes IS NOT NULL AND p.realm_changes IS NOT NULL
            """, tx);
        edges.Parameters.AddWithValue("$id", id);
        var affected = new List<(long Parent, long Child, long Ticks)>();
        using (var r = edges.ExecuteReader())
            while (r.Read()) affected.Add((r.GetInt64(0), r.GetInt64(1), r.GetInt64(2)));
        if (affected.Count > 0) {
            var current = ReadRealm(id, tx)!;
            foreach (var (parent, child, ticks) in affected) {
                var delta = RealmChange.Between(parent == id ? current : ReadRealm(parent, tx)!,
                                                child == id ? current : ReadRealm(child, tx)!, ticks);
                using var update = Command("UPDATE snapshots SET realm_changes = $value WHERE id = $id", tx);
                update.Parameters.AddWithValue("$id", child);
                update.Parameters.AddWithValue("$value", JsonSerializer.Serialize(delta, Storage));
                update.ExecuteNonQuery();
            }
        }
        return true;
    }

    // Atlas needs just the political register, without diplomacy or the noble roll.
    public Kingdom[] KingdomsAt(long id, SqliteTransaction? tx = null)
    {
        var kingdoms = new List<Kingdom>();
        using var cmd = Command("""
            SELECT faction_id, code, name, colour, renamed, state, leader, marshal
            FROM kingdoms WHERE snapshot_id = $id ORDER BY faction_id
            """, tx);
        cmd.Parameters.AddWithValue("$id", id);
        using var r = cmd.ExecuteReader();
        while (r.Read())
            kingdoms.Add(new(r.GetInt32(0), r.GetString(1), r.GetString(2), (uint)r.GetInt64(3),
                r.GetBoolean(4), Number(r,5), Number(r,6), Number(r,7)));
        return kingdoms.ToArray();
    }

    public RealmState? GetRealm(long id)
    {
        using var tx = db.BeginTransaction(deferred: true);
        var result = ReadRealm(id, tx);
        tx.Commit();
        return result;
    }

    RealmState? ReadRealm(long id, SqliteTransaction tx)
    {
        using var cmd = Command("", tx);
        cmd.Parameters.AddWithValue("$id", id);
        SqliteDataReader Query(string sql)
        {
            cmd.CommandText = sql;
            return cmd.ExecuteReader();
        }
        int? affiliation;
        string player;
        using (var r = Query("SELECT player_faction, player FROM snapshots WHERE id = $id AND realm_changes IS NOT NULL")) {
            if (!r.Read()) return null;
            affiliation = (int?)Number(r, 0);
            player = r.GetString(1);
        }
        var kingdoms = KingdomsAt(id, tx);
        var active = kingdoms.Where(k => k.Active == true).Select(k => k.Id).ToHashSet();
        var pairs = new List<DiplomaticPair>();
        using (var r = Query("""
            SELECT a, b, ab, ba, truce_ab, truce_ba, prov_ab, prov_ba
            FROM diplomacy WHERE snapshot_id = $id ORDER BY a, b
            """)) {
            DiplomaticSide Side(int offset) => new(r.IsDBNull(2+offset) ? null : r.GetFloat(2+offset),
                Number(r,4+offset), Number(r,6+offset));
            while (r.Read()) {
                int a = r.GetInt32(0), b = r.GetInt32(1);
                pairs.Add(new(a, b, Side(0), Side(1), active.Contains(a) && active.Contains(b)));
            }
        }
        var members = new List<RealmMember>();
        using (var r = Query("""
            SELECT troop_id, code, name, faction_id, occupation FROM nobles
            WHERE snapshot_id = $id AND faction_id IS NOT NULL
            """))
            while (r.Read())
                members.Add(new(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetInt32(3),
                    Noble.IsActive(Number(r,4))));
        return new(affiliation, player, kingdoms, pairs.ToArray(), members.ToArray());
    }

    public List<PoliticalInterval> PoliticalHistory(long id)
    {
        using var cmd = Command(PathSql + """
            SELECT p.id, s.id, p.game_date || ' ' || p.game_time, s.game_date || ' ' || s.game_time, s.realm_changes
            FROM path x JOIN snapshots s ON s.id = x.id JOIN snapshots p ON p.id = x.parent
            WHERE s.realm_changes <> '[]' ORDER BY x.depth DESC
            """);
        cmd.Parameters.AddWithValue("$id", id);
        using var r = cmd.ExecuteReader();
        var intervals = new List<PoliticalInterval>();
        while (r.Read())
            intervals.Add(new(r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetString(3),
                JsonSerializer.Deserialize<RealmChange[]>(r.GetString(4), Storage)!));
        return intervals;
    }
}
