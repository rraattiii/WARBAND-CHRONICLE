record BackupRecord(int Format, long CampaignId, string Campaign, long Snapshot, long? Parent, long Root,
    string Player, string Day, string Time, string Slot, string Game, DateTime CapturedUtc, long Size, string Hash);
record BackupEntry(string File, BackupRecord? Record, string Status, bool Protected, bool Managed);

sealed class BackupShelf(LocalFiles local, Preferences settings)
{
    static readonly object gate = new();
    public string Folder => Path.GetFullPath(Path.Join(settings.Destination ?? local.DefaultBackups, "Chronicle-Recovery"));
    string Receipts => Path.Join(local.Home,"Receipts");

    static void CheckPath(string folder)
    {
        if (!LocalFiles.Local(folder)) throw new IOException("Choose a local folder.");
        for (DirectoryInfo? d = new(folder); d != null; d = d.Parent)
            if (d.LinkTarget != null || (d.Exists && d.Attributes.HasFlag(FileAttributes.ReparsePoint)))
                throw new IOException("Choose a folder without file links.");
    }

    static bool Inside(string folder, string? root)
    {
        if (root == null) return false;
        string Normal(string p) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(p)) + Path.DirectorySeparatorChar;
        return Normal(folder).StartsWith(Normal(root),StringComparison.OrdinalIgnoreCase);
    }

    public void CheckFolder(string folder, string? source = null)
    {
        CheckPath(folder);
        var standard = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Mount&Blade Warband Savegames");
        var modules=settings.Module==null?null:Directory.GetParent(settings.Module);
        var game=modules?.Name.Equals("Modules",StringComparison.OrdinalIgnoreCase)==true?modules.Parent?.FullName:null;
        if (Inside(folder,game) || Inside(folder,settings.Saves) || Inside(folder,source) || Inside(folder,standard) ||
            Inside(folder,settings.Module) || Inside(folder,local.Inbox))
            throw new IOException("Choose a folder outside the game and its saves.");
    }

    string Receipt(string file) => Path.Join(Receipts, Path.GetFileNameWithoutExtension(file)+".json");
    record Proof(string PathName, string Metadata, bool Protected);
    BackupEntry Inspect(string stem, bool verify)
    {
        var file = stem + ".sav";
        var meta = stem + ".json";
        try {
            if (!Guid.TryParseExact(Path.GetFileName(stem),"N",out _) ||
                new FileInfo(meta).LinkTarget != null || new FileInfo(file).LinkTarget != null) throw new InvalidDataException();
            var r = LocalFiles.Read<BackupRecord>(meta);
            var day=r.Day?.Split('-');
            if (string.IsNullOrWhiteSpace(r.Slot) || string.IsNullOrWhiteSpace(r.Campaign) ||
                string.IsNullOrWhiteSpace(r.Player) || string.IsNullOrWhiteSpace(r.Time) ||
                day is not {Length:3} || !int.TryParse(day[0],out _) ||
                !int.TryParse(day[1],out var month) || month is <1 or >12 ||
                !int.TryParse(day[2],out var date) || date is <1 or >31)
                throw new InvalidDataException();
            if (r.Format != 1 || r.Game != "Native 1.174" || r.Size is <= 0 or > Capture.Limit ||
                r.Hash is not { Length: 64 } || !r.Hash.All(char.IsAsciiHexDigit)) throw new InvalidDataException();
            var receipt = Receipt(file);
            var proof = File.Exists(receipt) ? LocalFiles.Read<Proof>(receipt) : null;
            bool ours = proof != null && string.Equals(Path.GetFullPath(proof.PathName),file,
                StringComparison.OrdinalIgnoreCase) && proof.Metadata == LocalFiles.Hash(meta);
            if (proof != null && !ours) return new(file,r,"Receipt mismatch",true,false);
            var status = !File.Exists(file) ? "Missing" : new FileInfo(file).Length != r.Size ? "Damaged" :
                !verify ? "Unchecked" : LocalFiles.Hash(file) == r.Hash ? "Verified" : "Damaged";
            return new(file,r,status,proof?.Protected == true,ours);
        } catch (Exception) { return new(file,null,"Unreadable",true,false); }
    }

    public BackupEntry[] List(bool verify = false)
    {
        lock (gate) {
            CheckFolder(Folder);
            if (!Directory.Exists(Folder)) return [];
            return Directory.EnumerateFiles(Folder,"*.json").Select(f => Inspect(Path.ChangeExtension(f,null),verify))
                .OrderByDescending(e => e.Record?.CapturedUtc).ToArray();
        }
    }

    // Match exact contents across campaigns. Never borrow a success from the latest timestamp.
    public string ForSave(string hash)
    {
        try {
            bool failed=local.BackupFailed(hash);
            bool damaged=false, missing=false, unconfirmed=false;
            foreach(var entry in List().Where(e=>e.Record?.Hash==hash)){
                var current=Verify(entry);
                if (current.Managed && current.Record?.Hash==hash && current.Status=="Verified")
                    return "Verified backup for this save" + (failed?" · Another attempt failed.":".");
                if(current.Status=="Missing")missing=true;
                else if(current.Status=="Verified")unconfirmed=true;
                else damaged=true;
            }
            if(failed)return "Backup failed for this save. Check the backup folder and try again.";
            if(damaged)return "This save’s backup failed verification. Check Backups.";
            if(missing)return "This save’s backup is missing.";
            if(unconfirmed)return "A copy has no local receipt. Check it in Backups.";
            if(settings.Destination!=null && !Directory.Exists(settings.Destination) && settings.Destination!=local.DefaultBackups)
                return "Backup folder unavailable. Protection unknown.";
            return settings.Backups?"No verified backup here for this save.":"Backups off. No verified copy here.";
        } catch(Exception e) { local.Log("Check backup",e);return "Couldn’t check this save’s backup."; }
    }

    internal static void Copy(string source, string target, string hash, Action<Stream,Stream>? transfer=null)
    {
        string temp = target + "." + Guid.NewGuid().ToString("N") + ".part";
        try {
            using (var input = File.OpenRead(source))
            using (var output = new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                if (input.Length > Capture.Limit) throw new InvalidDataException();
                if(transfer==null)input.CopyTo(output);
                else transfer(input,output);
                output.Flush(true);
            }
            if (LocalFiles.Hash(temp) != hash) throw new IOException("Copy verification failed.");
            File.Move(temp,target);
            if (LocalFiles.Hash(target) != hash) throw new IOException("Destination changed.");
        } finally { File.Delete(temp); }
    }

    public static void Archive(LocalFiles local, Preferences settings, Capture capture, SnapshotInfo row,
        long campaign, string slot, long? branch = null)
    {
        var shelf = new BackupShelf(local,settings);
        if (row.Sha256 != capture.Hash || capture.Save.Version != 1174 || capture.Save.Module != 0 ||
            capture.Save.Native == null) throw new InvalidDataException();
        lock (gate) {
            shelf.CheckFolder(shelf.Folder);
            Directory.CreateDirectory(shelf.Folder);
            foreach (var entry in shelf.List().Where(e => e.Managed && e.Record?.CampaignId == campaign &&
                e.Record.Hash == row.Sha256))
                if (shelf.Verify(entry).Status == "Verified") return;
            var stem = Path.Combine(shelf.Folder, Guid.NewGuid().ToString("N"));
            string file = stem + ".sav", meta = stem + ".json";
            var data = new BackupRecord(1,campaign,row.Campaign,row.Id,row.ParentId,branch ?? row.Id,row.Player,
                row.CampaignDate,row.CampaignTime,slot,"Native 1.174",DateTime.UtcNow,
                new FileInfo(capture.PathName).Length,capture.Hash);
            Copy(capture.PathName,file,capture.Hash);
            LocalFiles.Write(meta,data);
            LocalFiles.Write(shelf.Receipt(file),new Proof(file,LocalFiles.Hash(meta),false));
            if (settings.Keep is 10 or 25 or 50) shelf.Retain(campaign, settings.Keep);
        }
    }

    public BackupEntry Verify(BackupEntry entry)
    {
        lock (gate) {
            CheckFolder(Folder);
            if (!string.Equals(Path.GetDirectoryName(Path.GetFullPath(entry.File)),Folder,StringComparison.OrdinalIgnoreCase)
                || Path.GetExtension(entry.File) != ".sav")
                throw new InvalidDataException();
            var current=Inspect(Path.ChangeExtension(entry.File,null),true);
            if(entry.Record!=null && current.Record!=null && current.Record!=entry.Record)
                return current with {Status="Changed",Managed=false};
            return current;
        }
    }

    public string Export(BackupEntry entry, string folder)
    {
        lock (gate) {
            CheckFolder(folder);
            if (Inside(folder,Folder) || !Directory.Exists(folder)) throw new IOException("Choose another folder.");
            var current = Verify(entry);
            if (current.Status != "Verified") throw new InvalidDataException("Recovery copy is unavailable.");
            var r=current.Record!;
            string slot=LocalFiles.Slot(r.Slot)?r.Slot[..4]:"Native";
            string path = Path.Join(folder,$"Warband-{slot}-{r.CapturedUtc.ToLocalTime():yyyy-MM-dd-HHmmss}-{r.Snapshot}.sav");
            Copy(current.File,path,current.Record!.Hash);
            return path;
        }
    }

    public void Protect(BackupEntry entry, bool protect)
    {
        lock (gate) {
            if (!Verify(entry).Managed) throw new InvalidOperationException();
            LocalFiles.Write(Receipt(entry.File),new Proof(entry.File,LocalFiles.Hash(Path.ChangeExtension(entry.File,".json")),protect));
        }
    }

    public void Remove(BackupEntry entry)
    {
        lock (gate) {
            var current = Verify(entry);
            if (!current.Managed || current.Protected || current.Status != "Verified") throw new InvalidOperationException();
            File.Delete(current.File);
            File.Delete(Path.ChangeExtension(current.File,".json"));
            File.Delete(Receipt(current.File));
        }
    }

    void Retain(long campaign, int count)
    {
        var entries = List().Where(e => e.Managed && e.Record?.CampaignId == campaign)
            .Select(Verify).Where(e => e.Status == "Verified").ToList();
        foreach (var e in entries.Skip(count).Where(e => !e.Protected)) {
            // Keep a verified copy for each branch root, including after a damaged newer copy.
            if (entries.Take(count).Any(s => s.Record!.Root == e.Record!.Root && Verify(s).Status == "Verified"))
                Remove(e);
        }
    }
}
