using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

record Preferences(string? Saves = null, string? Module = null, bool Recording = false, bool Tray = false,
    bool Notifications = true, bool Backups = false, string? Destination = null, int Keep = 0,
    bool Remember = true, long? Last = null, int Page = 0, bool PlainMap = false, long? LastTip = null)
{
    // Older preferences deliberately default to confirmation until the player opts in.
    public SlotLink? Follow {get;init;}
    public bool AutoContinue {get;init;}
    public bool CloseChosen {get;init;}
    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; init; }
}

sealed class LocalFiles
{
    public string Home { get; }
    public string Inbox => Path.Join(Home, "Review");
    public string Settings => Path.Join(Home, "Settings.json");
    public string Activity => Path.Join(Home, "Activity.log");
    public string FailedBackup => Path.Join(Home,"Backup-errors");
    public bool HasBackupErrors => Directory.Exists(FailedBackup) && Directory.EnumerateFiles(FailedBackup,"*.json").Any();
    public void BackupOutcome(string hash,bool failed)
    {
        if(hash.Length!=64 || !hash.All(char.IsAsciiHexDigit))throw new ArgumentException();
        string receipt=Path.Join(FailedBackup,hash+".json");
        try {
            if(failed)Write(receipt,DateTime.UtcNow);
            else if(File.Exists(receipt))File.Delete(receipt);
        } catch(Exception e){Log("Recovery receipt",e);}
    }
    public string DefaultBackups => Path.Join(Home, "Backups");
    public LocalFiles(string? profile)
    {
        if (profile != null && (profile.Length is 0 or > 64 || profile.Any(c =>
            !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_'))) throw new ArgumentException("Invalid profile.");
        string path = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(path)) throw new IOException("Local data is unavailable.");
        Home = Path.Combine(path, "Warband Chronicle", profile == null ? "" : "Profile-" + profile);
    }

    public static T Read<T>(string path) where T : class
    {
        if (new FileInfo(path).Length > 256 * 1024) throw new InvalidDataException();
        return JsonSerializer.Deserialize<T>(File.ReadAllBytes(path)) ?? throw new InvalidDataException();
    }

    public Preferences Load(out bool damaged)
    {
        damaged = false;
        if (!File.Exists(Settings)) return new();
        try {
            var p = Read<Preferences>(Settings);
            if (p.Keep is not (0 or 10 or 25 or 50) || p.Page is < 0 or > 5 ||
                new[] { p.Saves, p.Module, p.Destination }.Any(d => d != null && !Local(d)))
                throw new InvalidDataException();
            return p;
        } catch (Exception e) {
            Log("Settings", e);
            damaged = true;
            return new();
        }
    }

    public static bool Local(string path) => Path.IsPathFullyQualified(path) &&
        (!OperatingSystem.IsWindows() || (path[1] == ':' && new DriveInfo(path[..1]).DriveType is DriveType.Fixed or DriveType.Removable));

    public static void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string part = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            using (var file = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                JsonSerializer.Serialize(file, value);
                file.Flush(true);
            }
            File.Move(part, path, true);
        } finally { File.Delete(part); }
    }

    public void Log(string operation, Exception? error = null)
    {
        try {
            lock (logGate) {
                Directory.CreateDirectory(Home);
                if (File.Exists(Activity) && new FileInfo(Activity).Length > 65536)
                    File.Move(Activity, Activity + ".old", true);
                var frames=error==null?"":string.Join(" > ",new System.Diagnostics.StackTrace(error,false)
                    .GetFrames().Take(5).Select(f=>f.GetMethod()).OfType<System.Reflection.MethodBase>()
                    .Select(m=>$"{m.DeclaringType?.Name}.{m.Name}"));
                File.AppendAllText(Activity, $"{DateTime.UtcNow:O} {operation} {error?.GetType().Name} {error?.HResult:X} {frames}\n");
            }
        } catch { /* Logging must never interrupt recovery. */ }
    }
    static readonly object logGate = new();

    public static string Hash(string file)
    {
        using var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (s.Length > Capture.Limit) throw new InvalidDataException();
        return Convert.ToHexString(SHA256.HashData(s));
    }

    public static bool Slot(string? name) => name is { Length: 8 } &&
        name.StartsWith("sg", StringComparison.OrdinalIgnoreCase) && char.IsAsciiDigit(name[2]) &&
        char.IsAsciiDigit(name[3]) && name.EndsWith(".sav", StringComparison.OrdinalIgnoreCase);

    public bool BackupFailed(string hash) => File.Exists(Path.Join(FailedBackup,hash+".json"));

    bool InReview(string file) => string.Equals(Path.GetDirectoryName(Path.GetFullPath(file)),Inbox,StringComparison.OrdinalIgnoreCase);

    public string OriginalSlot(string file) => InReview(file) && Path.GetFileName(file).Length==73
        ? Path.GetFileName(file)[..4]+".sav" : Path.GetFileName(file);

    public void CheckPending(string file,string hash)
    {
        if(InReview(file) && (!Pending().Contains(file,StringComparer.OrdinalIgnoreCase) ||
            !Path.GetFileNameWithoutExtension(file).AsSpan(5).Equals(hash,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Waiting file has changed.");
    }

    public bool HasQuarantine => Directory.Exists(Path.Join(Inbox,"Changed"));
    public ReviewUsage Usage()
    {
        int count=0;
        long bytes=0;
        foreach(var path in Pending()){
            bytes+=Capture.Stamp(path).Length;
            count++;
        }
        return new(count,bytes);
    }

    public IEnumerable<string> Pending() => !Directory.Exists(Inbox) ? [] :
        Directory.EnumerateFiles(Inbox, "*.sav").Where(f => Path.GetFileName(f) is { Length: 73 } n &&
            Slot(n[..4] + ".sav") && n[4] == '-' && n[5..69].All(char.IsAsciiHexDigit))
            .OrderBy(File.GetLastWriteTimeUtc);
}

readonly record struct ReviewUsage(int Count,long Bytes)
{
    public bool Full => Count>=Recorder.ReviewLimit || Bytes>=Recorder.ByteLimit;
    public bool NearLimit => Count>=Recorder.ReviewLimit*4/5 || Bytes>=Recorder.ByteLimit*4/5;
}

sealed record Capture(string PathName, ParsedSave Save, string Hash, string Slot) : IDisposable
{
    public const long Limit = 128L * 1024 * 1024;
    public void Dispose() => File.Delete(PathName);
    public static (long Length, long Stamp) Stamp(string file)
    {
        var info = new FileInfo(file);
        if (!info.Exists) throw new FileNotFoundException();
        if ((info.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Linked save.");
        return (info.Length, info.LastWriteTimeUtc.Ticks);
    }

    public static async Task<Capture> Take(LocalFiles local, string file, string module, CancellationToken stop)
    {
        var before = Stamp(file);
        if (before.Length is <= 0 or > Limit) throw new InvalidDataException("Invalid save size.");
        Directory.CreateDirectory(local.Inbox);
        string part = Path.Combine(local.Inbox, Guid.NewGuid().ToString("N") + ".part");
        try {
            using (var source = new FileStream(file, FileMode.Open, FileAccess.Read,
                       FileShare.ReadWrite | FileShare.Delete, 65536, true))
            using (var output = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true)) {
                byte[] buffer = new byte[65536];
                long left = before.Length;
                while (left > 0) {
                    int read = await source.ReadAsync(buffer.AsMemory(0,(int)Math.Min(left,buffer.Length)),stop);
                    if (read == 0) throw new IOException("Short read.");
                    await output.WriteAsync(buffer.AsMemory(0,read),stop);
                    left -= read;
                }
            }
            if (Stamp(file) != before) throw new IOException("Save changed.");
            stop.ThrowIfCancellationRequested();
            var save = SaveParser.Read(part, module, out string hash);
            // Re-open the path to detect replacements, including same-length files.
            using var check = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (check.Length != before.Length || Convert.ToHexString(await SHA256.HashDataAsync(check,stop)) != hash ||
                Stamp(file) != before) throw new IOException("Save changed during capture.");
            return new(part,save,hash,Path.GetFileName(file));
        } catch { File.Delete(part); throw; }
    }

    public bool Preserve(LocalFiles local)
    {
        var path = Path.Combine(local.Inbox, $"{Slot[..4].ToLowerInvariant()}-{Hash}.sav");
        if (File.Exists(path)) {
            if (Capture.Stamp(path).Length<=Limit && LocalFiles.Hash(path)==Hash) return false;
            // A stale filename is not proof of a duplicate. Retain the changed bytes separately.
            var changed=Directory.CreateDirectory(Path.Join(local.Inbox,"Changed"));
            File.Move(path,Path.Join(changed.FullName,Guid.NewGuid().ToString("N")+"-"+Path.GetFileName(path)));
            local.Log("Changed waiting copy retained separately");
        }
        File.Move(PathName,path);
        return true;
    }
}
