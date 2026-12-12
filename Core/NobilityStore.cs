using Microsoft.Data.Sqlite;

record NobleRow(Noble Noble, long? Previous, int? PreviousFactionId)
{
    public long? Change => Noble.Relation - Previous;
    public bool? FactionChanged => Noble.FactionId == null || PreviousFactionId == null
        ? null : Noble.FactionId != PreviousFactionId;
}

record NobleObservation(long SnapshotId, string Date, string Time, bool Recorded, string? Name,
                        long? Relation, int? FactionId, string? Faction, long? Change, bool? FactionChanged);

record NobleHistory(List<NobleObservation> Observations)
{
    public long? Highest => Observations.Max(r => r.Relation);
    public long? Lowest => Observations.Min(r => r.Relation);
    public long? FirstAppearance => Observations.FirstOrDefault(r => r.Name != null)?.SnapshotId;
    public long? LastAppearance => Observations.LastOrDefault(r => r.Name != null)?.SnapshotId;
}

record Extreme(string Name, long Change, long SnapshotId, int Ties);
record Register(long SnapshotId, bool Recorded, List<NobleRow> Rows, Extreme? Improvement, Extreme? Decline)
{
    public int Positive => Rows.Count(r => r.Noble.Relation > 0);
    public int Negative => Rows.Count(r => r.Noble.Relation < 0);
    public int Neutral => Rows.Count(r => r.Noble.Relation == 0);
    public int Unknown => Rows.Count(r => r.Noble.Relation == null);
}

sealed partial class HistoryStore
{
    // The composite primary key serves both whole-page and one-troop lookups on the
    // selected ancestry. A separate marker distinguishes unprocessed and empty saves.
    const string NobilitySchema = """
        ALTER TABLE snapshots ADD COLUMN nobility_ready INTEGER;
        CREATE TABLE nobles (
            snapshot_id INTEGER NOT NULL REFERENCES snapshots(id),
            troop_id INTEGER NOT NULL, code TEXT NOT NULL, name TEXT NOT NULL, origin TEXT NOT NULL,
            faction_id INTEGER, faction TEXT, ruler INTEGER, occupation INTEGER, renown INTEGER,
            controversy INTEGER, base_relation INTEGER, reputation INTEGER, relation INTEGER,
            captive INTEGER, party TEXT, center TEXT,
            PRIMARY KEY(snapshot_id, troop_id)
        ) WITHOUT ROWID;
        PRAGMA user_version = 3;
        """;

    bool FillNobles(long snapshotId, List<Noble> nobles, SqliteTransaction tx)
    {
        using var check = Command("SELECT nobility_ready FROM snapshots WHERE id = $id", tx);
        check.Parameters.AddWithValue("$id", snapshotId);
        if (check.ExecuteScalar() is long) {
            // A first import without variables.txt can leave honour-dependent relations unknown.
            // Only restore missing results from the same identity and recorded inputs.
            using var missing = Command("""
                SELECT troop_id FROM nobles WHERE snapshot_id = $id AND relation IS NULL
                """, tx);
            missing.Parameters.AddWithValue("$id", snapshotId);
            var ids = new HashSet<int>();
            using (var reader = missing.ExecuteReader())
                while (reader.Read()) ids.Add(reader.GetInt32(0));
            if (ids.Count == 0) return false;
            using var restore = Command("""
                UPDATE nobles SET relation = $value WHERE snapshot_id = $id AND troop_id = $troop
                AND code = $code AND base_relation = $base AND reputation = $rep AND relation IS NULL
                """, tx);
            int updates = 0;
            foreach (var n in nobles.Where(n => n.Relation != null && ids.Contains(n.TroopId))) {
                restore.Parameters.Clear();
                restore.Parameters.AddWithValue("$id", snapshotId);
                restore.Parameters.AddWithValue("$troop", n.TroopId);
                restore.Parameters.AddWithValue("$code", n.Id);
                restore.Parameters.AddWithValue("$base", n.BaseRelation);
                restore.Parameters.AddWithValue("$rep", n.Reputation);
                restore.Parameters.AddWithValue("$value", n.Relation);
                updates += restore.ExecuteNonQuery();
            }
            return updates != 0;
        }

        using var insert = Command("""
            INSERT INTO nobles (snapshot_id, troop_id, code, name, origin, faction_id, faction, ruler,
                occupation, renown, controversy, base_relation, reputation, relation, captive, party, center)
            VALUES ($snapshot,$troop,$code,$name,$origin,$factionId,$faction,$ruler,$occupation,$renown,
                $controversy,$base,$rep,$relation,$captive,$party,$center)
            """, tx);
        foreach (var key in new[] { "$snapshot","$troop","$code","$name","$origin","$factionId","$faction",
            "$ruler","$occupation","$renown","$controversy","$base","$rep","$relation","$captive","$party","$center" })
            insert.Parameters.AddWithValue(key, DBNull.Value);
        insert.Prepare();
        var keys = new HashSet<string>();
        foreach (var n in nobles) {
            if (!keys.Add(n.Id)) throw new InvalidDataException("Duplicate Native noble identifier.");
            object?[] values = [snapshotId, n.TroopId, n.Id, n.Name, n.Origin, n.FactionId, n.Faction, n.Ruler,
                n.Occupation, n.Renown, n.Controversy, n.BaseRelation, n.Reputation, n.Relation, n.Captive, n.Party, n.Center];
            for (int i = 0; i < values.Length; i++) insert.Parameters[i].Value = values[i] ?? DBNull.Value;
            insert.ExecuteNonQuery();
        }
        using var mark = Command("UPDATE snapshots SET nobility_ready = 1 WHERE id = $id", tx);
        mark.Parameters.AddWithValue("$id", snapshotId);
        mark.ExecuteNonQuery();
        return true;
    }

    // Snapshot IDs are global. The existing compound parent FK enforces campaign membership.
    const string PathSql = """
        WITH RECURSIVE path(id, parent, depth) AS (
            SELECT id, parent_id, 0 FROM snapshots WHERE id = $id
            UNION ALL
            SELECT s.id, s.parent_id, p.depth + 1 FROM path p JOIN snapshots s ON s.id = p.parent
        )

        """;

    static long? Number(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetInt64(i);
    static string? Label(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);
    static bool? Flag(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetBoolean(i);

    public Register DirectoryAt(long id)
    {
        using var tx = db.BeginTransaction(deferred: true);
        using var read = Command("""
            SELECT s.nobility_ready, n.troop_id, n.code, n.name, n.origin, n.faction_id, n.faction,
                n.ruler, n.occupation, n.renown, n.controversy, n.base_relation, n.reputation, n.relation,
                n.captive, n.party, n.center, old.relation, old.faction_id
            FROM snapshots s LEFT JOIN nobles n ON n.snapshot_id = s.id
            LEFT JOIN nobles old ON old.snapshot_id = s.parent_id AND old.troop_id = n.troop_id AND old.code = n.code
            WHERE s.id = $id
            """, tx);
        read.Parameters.AddWithValue("$id", id);
        var rows = new List<NobleRow>();
        bool recorded = false;
        using (var r = read.ExecuteReader()) {
            while (r.Read()) {
                recorded = !r.IsDBNull(0);
                if (r.IsDBNull(1)) continue;
                var n = new Noble(r.GetInt32(1), r.GetString(2), r.GetString(3), r.GetString(4),
                    (int?)Number(r,5), Label(r,6), Flag(r,7), Number(r,8), Number(r,9), Number(r,10),
                    Number(r,11), Number(r,12), Number(r,13), Flag(r,14), Label(r,15), Label(r,16));
                rows.Add(new(n, Number(r,17), (int?)Number(r,18)));
            }
        }
        // Stream only observed nonzero changes. Retain ties without arbitrarily ranking names.
        using var moves = Command(PathSql + """
            SELECT n.name, n.relation - old.relation, p.id
            FROM path p JOIN nobles n ON n.snapshot_id = p.id
            JOIN nobles old ON old.snapshot_id = p.parent AND old.troop_id = n.troop_id AND old.code = n.code
            WHERE n.relation <> old.relation
            """, tx);
        moves.Parameters.AddWithValue("$id", id);
        Extreme? best = null, worst = null;
        using (var r = moves.ExecuteReader()) {
            while (r.Read()) {
                long change = r.GetInt64(1);
                ref var limit = ref (change > 0 ? ref best : ref worst);
                if (limit == null || Math.Abs(change) > Math.Abs(limit.Change))
                    limit = new(r.GetString(0), change, r.GetInt64(2), 1);
                else if (change == limit.Change) limit = limit with { Ties = limit.Ties + 1 };
            }
        }
        tx.Commit();
        return new(id, recorded, rows, best, worst);
    }

    public NobleHistory HistoryOf(long id, int troop, string code)
    {
        using var cmd = Command(PathSql + """
            SELECT s.id, s.game_date, s.game_time, s.nobility_ready, n.name, n.relation, n.faction_id, n.faction
            FROM path p JOIN snapshots s ON s.id = p.id
            LEFT JOIN nobles n ON n.snapshot_id = s.id AND n.troop_id = $troop AND n.code = $code
            ORDER BY p.depth DESC
            """);
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$troop", troop);
        cmd.Parameters.AddWithValue("$code", code);
        var records = new List<NobleObservation>();
        using var r = cmd.ExecuteReader();
        while (r.Read()) {
            var previous = records.LastOrDefault();
            int? faction = (int?)Number(r,6);
            long? relation = Number(r,5);
            records.Add(new(r.GetInt64(0), r.GetString(1), r.GetString(2), !r.IsDBNull(3), Label(r,4),
                relation, faction, Label(r,7), relation - previous?.Relation,
                faction == null || previous?.FactionId == null ? null : faction != previous.FactionId));
        }
        return new(records);
    }
}
