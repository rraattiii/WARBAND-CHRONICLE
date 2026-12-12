using Microsoft.Data.Sqlite;
using System.Threading.Channels;

record SlotLink(string Folder, string Slot, long Campaign, string Key);

sealed partial class HistoryStore
{
    public SlotLink Associate(long snapshot, string folder, string slot)
    {
        if (!LocalFiles.Slot(slot)) throw new ArgumentException("Choose a numbered save slot.");
        using var cmd = Command("SELECT campaign_id, signature_key FROM snapshots WHERE id=$id");
        cmd.Parameters.AddWithValue("$id",snapshot);
        using var row = cmd.ExecuteReader();
        if (!row.Read() || row.IsDBNull(1)) throw new InvalidOperationException("Import this save again to confirm its identity.");
        return new(folder, slot, row.GetInt64(0), row.GetString(1));
    }

    public (long Id, long Ticks, string Label)? RecordingTip(long campaign, string key, SqliteTransaction? tx = null)
    {
        // A slot is bound explicitly. Multiple tips, competing campaigns, changed keys
        // or an unconfirmed tip always require review, even after a restart.
        using var cmd = Command("""
            SELECT s.id,s.game_ticks,c.label,s.signature_key FROM snapshots s
            JOIN campaigns c ON c.id=s.campaign_id WHERE c.id=$campaign AND c.archived=0
            AND NOT EXISTS (SELECT 1 FROM snapshots other WHERE other.signature_key=$key AND other.campaign_id<>c.id)
            AND NOT EXISTS (SELECT 1 FROM snapshots child WHERE child.parent_id=s.id)
            LIMIT 2
            """,tx);
        cmd.Parameters.AddWithValue("$campaign",campaign);
        cmd.Parameters.AddWithValue("$key",key);
        using var r = cmd.ExecuteReader();
        if (!r.Read() || r.IsDBNull(3) || r.GetString(3) != key) return null;
        var result = (r.GetInt64(0),r.GetInt64(1),r.GetString(2));
        return r.Read() ? null : result;
    }

    public bool Known(string hash)
    {
        using var cmd = Command("SELECT 1 FROM snapshots WHERE sha256=$hash LIMIT 1");
        cmd.Parameters.AddWithValue("$hash", hash);
        return cmd.ExecuteScalar() != null;
    }
}

sealed class Recorder(string? profile, LocalFiles local, Preferences options, Action<string> status) : IAsyncDisposable
{
    readonly CancellationTokenSource lifetime = new();
    readonly Channel<bool> signal = Channel.CreateBounded<bool>(1);
    readonly object gate = new();
    readonly HashSet<string> pending = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,(long,long)> seen = new(StringComparer.OrdinalIgnoreCase);
    FileSystemWatcher? watcher;
    Task? worker;
    bool gap, reset;
    string Folder => options.Saves!;
    public static string Mapping(LocalFiles local, string slot) =>
        LocalFiles.Slot(slot) ? Path.Join(local.Home, slot[..4].ToLowerInvariant()+".json") : throw new ArgumentException();

    public void Start()
    {
        if (!options.Recording || options.Saves == null || options.Module == null || worker != null)
            throw new InvalidOperationException("Select a save folder and Native module first.");
        worker = Task.Run(() => Run(lifetime.Token));
    }

    void Queue(string? name)
    {
        if (!LocalFiles.Slot(name)) return; // The automatic backup is only offered for manual import.
        lock (gate) if (!pending.Add(name!)) gap = true;
        signal.Writer.TryWrite(true);
    }

    public void Reconcile()
    {
        lock (gate) reset = true;
        signal.Writer.TryWrite(true);
    }

    void Connect()
    {
        watcher?.Dispose();
        watcher = null;
        if (!Directory.Exists(Folder)) return;
        watcher = new FileSystemWatcher(Folder) {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite | NotifyFilters.DirectoryName
        };
        watcher.Created += (_, e) => Queue(e.Name);
        watcher.Changed += (_, e) => Queue(e.Name);
        watcher.Deleted += (_, e) => Queue(e.Name);
        watcher.Renamed += (_, e) => { Queue(e.OldName); Queue(e.Name); };
        watcher.Error += (_, _) => { lock (gate) gap = true; Reconcile(); };
        watcher.EnableRaisingEvents = true;
    }

    async Task Run(CancellationToken stop)
    {
        bool first = true;
        try {
            while (!stop.IsCancellationRequested) {
                try {
                    bool rescan = first || watcher == null;
                    if (!first) {
                        using var alarm = CancellationTokenSource.CreateLinkedTokenSource(stop);
                        alarm.CancelAfter(TimeSpan.FromSeconds(watcher == null ? 10 : 90));
                        try { await signal.Reader.ReadAsync(alarm.Token); }
                        catch (OperationCanceledException) when (!stop.IsCancellationRequested) { rescan = true; }
                    }
                    first = false;
                    await Task.Delay(450,stop);
                    string[] names;
                    lock (gate) {
                        if (reset) { rescan = true; reset = false; seen.Clear(); }
                        if (gap) { status("Several writes overlapped. Intermediate saves may be missing."); gap = false; }
                        names = pending.ToArray();
                        pending.Clear();
                    }
                    if (rescan) {
                        Connect();
                        if (watcher == null) { status("Waiting for the selected save folder."); continue; }
                        var files = Directory.EnumerateFiles(Folder,"*.sav").Select(Path.GetFileName)
                            .OfType<string>().Where(LocalFiles.Slot).ToArray();
                        foreach (string old in seen.Keys.Except(files,StringComparer.OrdinalIgnoreCase).ToArray()) seen.Remove(old);
                        names = names.Concat(files.Where(n => !seen.TryGetValue(n,out var stamp) ||
                            Capture.Stamp(Path.Join(Folder,n)) != stamp)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                    }
                    foreach (var name in names) {
                        stop.ThrowIfCancellationRequested();
                        await Process(name, stop);
                    }
                } catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
                catch (Exception e) {
                    watcher?.Dispose(); watcher = null;
                    local.Log("Watch",e);
                    status("Recording interrupted. Checking again shortly.");
                }
            }
        } finally { watcher?.Dispose(); }
    }

    async Task Process(string name, CancellationToken stop)
    {
        string path = Path.Join(Folder, name);
        for (int attempt = 0; attempt < 5; attempt++) {
            if (!File.Exists(path)) { seen.Remove(name); return; }
            try {
                var before = Capture.Stamp(path);
                await Task.Delay(280 + attempt * 250, stop);
                if (Capture.Stamp(path) != before) throw new IOException("Save still changing.");
                using var item = await Capture.Take(local,path,options.Module!,stop);
                stop.ThrowIfCancellationRequested();
                try { Accept(item); }
                catch {
                    item.Preserve(local);
                    throw;
                }
                seen[name] = before;
                return;
            } catch (OperationCanceledException) when (stop.IsCancellationRequested) { throw; }
            catch (Exception e) {
                if (attempt < 4 && e is IOException or InvalidDataException or SqliteException) continue;
                local.Log("Capture",e);
                status("A save could not be recorded. Check the review queue and Native folders.");
                return;
            }
        }
    }

    void Accept(Capture item)
    {
        using var db = new HistoryStore(profile);
        string map = Mapping(local,item.Slot);
        var link = File.Exists(map) ? LocalFiles.Read<SlotLink>(map) : null;
        if (link != null && link.Key == item.Save.SignatureKey &&
            string.Equals(link.Slot,item.Slot,StringComparison.OrdinalIgnoreCase) &&
            string.Equals(link.Folder,Folder,StringComparison.OrdinalIgnoreCase) &&
            db.RecordingTip(link.Campaign,link.Key) is {} tip) {
            var rows = db.Snapshots(tip.Label);
            if (rows.Any(r => r.Sha256 == item.Hash)) return;
            if (item.Save.RawGameTime > (ulong)tip.Ticks) {
                var imported = db.Import(tip.Label,item.Save,item.Hash,tip.Id,false,recordingKey:link.Key);
                if (imported.Imported) {
                    if (options.Backups) BackupShelf.Archive(local,options,item,db.Get(imported.SnapshotId).Info, link.Campaign, item.Slot,
                        CampaignHistory.Lineage(rows,tip.Id)[0]);
                    status("Campaign recorded.");
                }
                return;
            }
        } else if (db.Known(item.Hash)) return;
        if (item.Preserve(local)) status("A save needs review.");
    }

    public async ValueTask DisposeAsync()
    {
        lifetime.Cancel();
        if (worker != null) try { await worker; } catch (OperationCanceledException) { }
        lifetime.Dispose();
    }
}
