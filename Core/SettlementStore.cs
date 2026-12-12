using Microsoft.Data.Sqlite;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

sealed partial class HistoryStore
{
    // NULL marks an older snapshot without the register. [] is a recorded save
    // with no confirmed transfer from its direct parent.
    const string SettlementSchema = """
        ALTER TABLE snapshots ADD COLUMN transfers TEXT;
        CREATE TABLE rolls (
            id INTEGER PRIMARY KEY, digest BLOB NOT NULL UNIQUE, contents BLOB NOT NULL
        );
        CREATE TABLE settlements (
            snapshot_id INTEGER NOT NULL REFERENCES snapshots(id),
            code TEXT NOT NULL, name TEXT NOT NULL, kind TEXT NOT NULL,
            faction_id INTEGER, kingdom TEXT, lord INTEGER, owner_code TEXT, owner_name TEXT,
            prosperity INTEGER, relation INTEGER, status TEXT, bound_code TEXT, bound_name TEXT,
            buildings INTEGER, rents INTEGER, tariffs INTEGER, product TEXT, x REAL, y REAL,
            garrison INTEGER, prisoners INTEGER, roll_id INTEGER REFERENCES rolls(id),
            PRIMARY KEY(snapshot_id, code)
        ) WITHOUT ROWID;
        PRAGMA user_version = 5;
        """;

    long StoreRoll(GarrisonStack[] roster, SqliteTransaction tx)
    {
        // Hash the canonical list before compression. Reuse identical rolls even
        // across branches without depending on which save was imported first.
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(roster, Storage);
        using var cmd = Command("SELECT id FROM rolls WHERE digest = $hash", tx);
        cmd.Parameters.AddWithValue("$hash", SHA256.HashData(bytes));
        if (cmd.ExecuteScalar() is long existing) return existing;
        using var buffer = new MemoryStream();
        using (var stream = new BrotliStream(buffer, CompressionLevel.Fastest, true)) stream.Write(bytes);
        cmd.CommandText = "INSERT INTO rolls(digest, contents) VALUES($hash, $data) RETURNING id";
        cmd.Parameters.AddWithValue("$data", buffer.ToArray());
        return (long)cmd.ExecuteScalar()!;
    }

    bool FillSettlements(long id, Settlement[] places, SqliteTransaction tx)
    {
        using var mark = Command("UPDATE snapshots SET transfers = '[]' WHERE id = $id AND transfers IS NULL", tx);
        mark.Parameters.AddWithValue("$id", id);
        if (places.Length == 0 || mark.ExecuteNonQuery() == 0) return false;

        using var insert = Command("""
            INSERT INTO settlements VALUES ($id,$code,$name,$kind,$faction,$kingdom,$lord,$owner,$title,
                $wealth,$relation,$status,$parent,$bound,$buildings,$rents,$tariffs,$product,$x,$y,
                $size,$prisoners,$roll)
            """, tx);
        insert.Prepare();
        foreach (var s in places) {
            insert.Parameters.Clear();
            void Set(string key, object? value) => insert.Parameters.AddWithValue(key, value ?? DBNull.Value);
            Set("$id", id);
            Set("$code", s.Code); Set("$name", s.Name); Set("$kind", s.Kind);
            Set("$faction", s.FactionId); Set("$kingdom", s.Kingdom);
            Set("$lord", s.Lord); Set("$owner", s.OwnerCode); Set("$title", s.OwnerName);
            Set("$wealth", s.Prosperity); Set("$relation", s.Relation); Set("$status", s.Status);
            Set("$parent", s.BoundCode); Set("$bound", s.BoundName); Set("$buildings", s.Buildings);
            Set("$rents", s.Rents); Set("$tariffs", s.Tariffs); Set("$product", s.EnterpriseProduct);
            Set("$x", s.X); Set("$y", s.Y);
            Set("$size", s.Garrison); Set("$prisoners", s.Prisoners);
            Set("$roll", s.Roster == null ? null : StoreRoll(s.Roster, tx));
            insert.ExecuteNonQuery();
        }
        // Enrichment can complete either end of an edge, including several children.
        using var edges = Command("""
            SELECT p.id, s.id FROM snapshots s JOIN snapshots p ON p.id = s.parent_id
            WHERE (s.id = $id OR p.id = $id) AND s.transfers IS NOT NULL AND p.transfers IS NOT NULL
            """, tx);
        edges.Parameters.AddWithValue("$id", id);
        var affected = new List<(long Parent, long Child)>();
        using (var r = edges.ExecuteReader())
            while (r.Read()) affected.Add((r.GetInt64(0), r.GetInt64(1)));
        foreach (var (parent, child) in affected) {
            var transfers = Transfer.Between(parent == id ? places : SettlementsAt(parent, tx),
                                              child == id ? places : SettlementsAt(child, tx));
            using var update = Command("UPDATE snapshots SET transfers = $value WHERE id = $id", tx);
            update.Parameters.AddWithValue("$id", child);
            update.Parameters.AddWithValue("$value", JsonSerializer.Serialize(transfers, Storage));
            update.ExecuteNonQuery();
        }
        return true;
    }

    const string PlaceColumns = """
        t.code, t.name, t.kind, t.faction_id, t.kingdom, t.lord, t.owner_code, t.owner_name,
        t.prosperity, t.relation, t.status, t.bound_code, t.bound_name, t.buildings,
        t.rents, t.tariffs, t.product, t.x, t.y, t.garrison, t.prisoners
        """;

    static Settlement Place(SqliteDataReader r) => new(r.GetString(0), r.GetString(1), r.GetString(2),
        (int?)Number(r,3), Label(r,4), Number(r,5), Label(r,6), Label(r,7), Number(r,8), Number(r,9),
        Label(r,10), Label(r,11), Label(r,12), (int?)Number(r,13), Number(r,14), Number(r,15), Label(r,16),
        r.IsDBNull(17) ? null : r.GetFloat(17), r.IsDBNull(18) ? null : r.GetFloat(18),
        Number(r,19), Number(r,20), null);

    public Settlement[] SettlementsAt(long id, SqliteTransaction? tx = null)
    {
        using var cmd = Command($"SELECT {PlaceColumns} FROM settlements t WHERE snapshot_id = $id", tx);
        cmd.Parameters.AddWithValue("$id", id);
        using var r = cmd.ExecuteReader();
        List<Settlement> rows = [];
        while (r.Read()) rows.Add(Place(r));
        return rows.ToArray();
    }

    // Preserve gaps in the selected ancestry. Only decompress the chosen save's roll.
    public List<SettlementVisit> SettlementHistory(long id, string code)
    {
        using var cmd = Command(PathSql + $"""
            SELECT {PlaceColumns}, s.id, s.game_date, s.game_time, b.contents
            FROM path x JOIN snapshots s ON s.id = x.id
            LEFT JOIN settlements t ON t.snapshot_id = x.id AND t.code = $code
            LEFT JOIN rolls b ON x.depth = 0 AND b.id = t.roll_id
            ORDER BY x.depth DESC
            """);
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$code", code);
        using var r = cmd.ExecuteReader();
        List<SettlementVisit> visits = [];
        while (r.Read()) {
            var place = r.IsDBNull(0) ? null : Place(r);
            if (place != null && !r.IsDBNull(24)) {
                using var stream = new BrotliStream(r.GetStream(24), CompressionMode.Decompress);
                place = place with { Roster = JsonSerializer.Deserialize<GarrisonStack[]>(stream, Storage) };
            }
            visits.Add(new(r.GetInt64(21), r.GetString(22), r.GetString(23), place));
        }
        return visits;
    }
}
