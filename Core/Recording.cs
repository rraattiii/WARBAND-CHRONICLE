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

    public SnapshotInfo? LastRecorded(string? hash=null)
    {
        using var cmd=Command(hash==null?"SELECT id FROM snapshots ORDER BY id DESC LIMIT 1":
            "SELECT id FROM snapshots WHERE sha256=$hash ORDER BY id DESC LIMIT 1");
        if(hash!=null)cmd.Parameters.AddWithValue("$hash",hash);
        return cmd.ExecuteScalar() is long id?Get(id).Info:null;
    }

    public bool Known(string hash)
    {
        using var cmd = Command("SELECT 1 FROM snapshots WHERE sha256=$hash LIMIT 1");
        cmd.Parameters.AddWithValue("$hash", hash);
        return cmd.ExecuteScalar() != null;
    }
}

enum CapturePhase { Starting, Watching, Detected, Writing, Captured, Review, Imported, Duplicate,
    BackingUp, BackupFailed, Unreadable, Interrupted, FolderMissing, Full }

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
    long? observedTip;
    readonly HashSet<string> failures=new(StringComparer.OrdinalIgnoreCase);
    public CapturePhase Phase { get; private set; }
    public string? LastHash { get; private set; }
    void Report(CapturePhase phase,string notice) { Phase=phase; status(notice); }

    public bool Connected { get;private set; }
    public bool Faulted { get;private set; }
    public bool Full { get;private set; }
    public bool HasSeenSave { get;private set; }
    public const int ReviewLimit=100;
    public const long ByteLimit=512L*1024*1024;

    internal static bool CanContinue(bool optedIn,long? observed,long tip,long ticks,ParsedSave candidate,
        string key,string player,bool known) =>
        optedIn && !known && observed==tip && candidate.SignatureKey==key && candidate.Player==player &&
        candidate.RawGameTime>(ulong)ticks;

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
        if (!Directory.Exists(Folder)) {Connected=false;observedTip=null;return;}
        watcher = new FileSystemWatcher(Folder) {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite | NotifyFilters.DirectoryName
        };
        watcher.Created += (_, e) => Queue(e.Name);
        watcher.Changed += (_, e) => Queue(e.Name);
        watcher.Deleted += (_, e) => Queue(e.Name);
        watcher.Renamed += (_, e) => { Queue(e.OldName); Queue(e.Name); };
        watcher.Error += (_, _) => { lock (gate) gap = true; Reconcile(); };
        watcher.EnableRaisingEvents = true;
        if(!Connected){
            Connected=true;
            Faulted=failures.Count>0;
            Report(CapturePhase.Watching,"Checking numbered saves.");
        }
    }

    async Task Run(CancellationToken stop)
    {
        bool first = true;
        try {
            while (!stop.IsCancellationRequested) {
                try {
                    if(first){
                        if(local.Usage().Full){
                            Full=true;
                            Report(CapturePhase.Full,"Recording paused. Review waiting saves to free space.");
                            break;
                        }
                    }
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
                        if (reset) { rescan = true; reset = false; seen.Clear(); observedTip=null; }
                        if (gap) { status("Several writes overlapped. Intermediate saves may be missing."); gap = false; }
                        names = pending.ToArray();
                        pending.Clear();
                    }
                    if (rescan) {
                        Connect();
                        if (watcher == null) { Report(CapturePhase.FolderMissing,"Waiting for the selected save folder."); continue; }
                        var files = Directory.EnumerateFiles(Folder,"*.sav").Select(Path.GetFileName)
                            .OfType<string>().Where(LocalFiles.Slot).ToArray();
                        foreach (string old in seen.Keys.Except(files,StringComparer.OrdinalIgnoreCase).ToArray()) seen.Remove(old);
                        names = names.Concat(files.Where(n => !seen.TryGetValue(n,out var stamp) ||
                            Capture.Stamp(Path.Join(Folder,n)) != stamp)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                    }
                    foreach (var name in names) {
                        if(Full)return;
                        stop.ThrowIfCancellationRequested();
                        await Process(name, stop);
                    }
                } catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
                catch (Exception e) {
                    watcher?.Dispose(); watcher = null;
                    Connected=false;observedTip=null;Faulted=true;
                    local.Log("Watch",e);
                    Report(CapturePhase.Interrupted,"Recording interrupted. Checking again shortly.");
                }
            }
        } finally { watcher?.Dispose(); }
    }

    async Task Process(string name, CancellationToken stop)
    {
        string path = Path.Join(Folder, name);
        for (int attempt = 0; attempt < 5; attempt++) {
            if (!File.Exists(path)) {
                seen.Remove(name);
                if(string.Equals(name,options.Follow?.Slot,StringComparison.OrdinalIgnoreCase))observedTip=null;
                failures.Remove(name);Faulted=failures.Count>0;
                status("A slot is no longer available.");
                return;
            }
            try {
                if(attempt==0) Report(CapturePhase.Detected,"Save found. Checking the file…");
                var before = Capture.Stamp(path);
                await Task.Delay(280 + attempt * 250, stop);
                if (Capture.Stamp(path) != before) throw new IOException("Save still changing.");
                using var item = await Capture.Take(local,path,options.Module!,stop);
                stop.ThrowIfCancellationRequested();
                Phase=CapturePhase.Captured;
                CommitOrPreserve(item);
                if(Full)return;
                seen[name] = before;
                return;
            } catch (OperationCanceledException) when (stop.IsCancellationRequested) { throw; }
            catch (Exception e) {
                if (attempt < 4 && e is IOException or InvalidDataException or SqliteException) {
                    if(attempt==0) Report(CapturePhase.Writing,"Waiting for a stable, readable save…");
                    continue;
                }
                observedTip=null;
                failures.Add(name);Faulted=true;
                local.Log("Capture",e);
                Report(CapturePhase.Unreadable,"A save could not be recorded. Check that it’s a complete Native 1.174 save.");
                return;
            }
        }
    }

    internal void CommitOrPreserve(Capture item)
    {
        HasSeenSave=true;
        LastHash=item.Hash;
        failures.Remove(item.Slot);
        Faulted=failures.Count>0;
        try { Accept(item); }
        catch(Exception e) {
            observedTip=null;
            QueueReview(item,"History could not be updated. The save is waiting for review.");
            failures.Add(item.Slot);Faulted=true;
            local.Log("History write",e);
            status("Recording error. Check the waiting save.");
        }
    }

    // Reconnects begin untrusted. Observe the exact sole tip before accepting later
    // writes. The opted-in policy remains an assumption, even on an uninterrupted slot.
    void Accept(Capture item)
    {
        using var db = new HistoryStore(profile);
        var link=options.Follow;
        var waiting=local.Pending().FirstOrDefault(f=>Path.GetFileNameWithoutExtension(f)[5..]==item.Hash &&
            string.Equals(Path.GetFileName(f)[..4],item.Slot[..4],StringComparison.OrdinalIgnoreCase));
        if(waiting!=null){
            if(string.Equals(link?.Slot,item.Slot,StringComparison.OrdinalIgnoreCase))observedTip=null;
            QueueReview(item,"A save is still waiting for review.");
            return;
        }
        bool known=db.Known(item.Hash);
        if(link!=null && string.Equals(link.Slot,item.Slot,StringComparison.OrdinalIgnoreCase) &&
            string.Equals(link.Folder,Folder,StringComparison.OrdinalIgnoreCase)) {
            var previous=observedTip;
            observedTip=null;
            if(db.RecordingTip(link.Campaign,link.Key) is {} tip){
                var rows=db.Snapshots(tip.Label);
                var current=rows.Single(r=>r.Id==tip.Id);
                if(current.Sha256==item.Hash){
                    observedTip=tip.Id;
                    Report(CapturePhase.Duplicate,"This slot matches the latest entry.");
                    return;
                }
                if(CanContinue(options.AutoContinue,previous,tip.Id,tip.Ticks,item.Save,link.Key,current.Player,known)){
                    var added=db.Import(tip.Label,item.Save,item.Hash,tip.Id,false,recordingKey:link.Key);
                    if(!added.Imported){Report(CapturePhase.Duplicate,"Already recorded.");return;}
                    observedTip=added.SnapshotId;
                    if(options.Backups) {
                        Report(CapturePhase.BackingUp,"Recorded. Checking the backup…");
                        try {
                            BackupShelf.Archive(local,options,item,db.Get(added.SnapshotId).Info,link.Campaign,item.Slot,
                                CampaignHistory.Lineage(rows,tip.Id)[0]);
                            local.BackupOutcome(item.Hash,false);
                        } catch(Exception e){
                            local.BackupOutcome(item.Hash,true);
                            local.Log("Backup",e);
                            QueueReview(item,"Campaign recorded. Backup failed. Review the copy to try again.");
                            return;
                        }
                    }
                    Report(CapturePhase.Imported,"Campaign recorded.");
                    return;
                }
            }
            if(known) {
                Report(CapturePhase.Duplicate,"A previous save has returned. New saves will need confirmation.");
                return;
            }
        } else if(known){Report(CapturePhase.Duplicate,"This save is already in your history.");return;}
        QueueReview(item,"A save needs review.");
    }

    void QueueReview(Capture item,string message)
    {
        item.Preserve(local);
        Full=local.Usage().Full;
        Report(Full?CapturePhase.Full:local.BackupFailed(item.Hash)?CapturePhase.BackupFailed:CapturePhase.Review,
            Full?"Recording paused. Review waiting saves to free space.":message);
    }

    public async ValueTask DisposeAsync()
    {
        lifetime.Cancel();
        if (worker != null) try { await worker; } catch (OperationCanceledException) { }
        lifetime.Dispose();
    }
}
