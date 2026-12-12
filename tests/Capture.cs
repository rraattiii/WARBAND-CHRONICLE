#!/usr/bin/env dotnet
#:property PublishAot=false
#:property AssemblyName=Chronicle
#:property NuGetAudit=false
#:project ../Core/Chronicle.Core.csproj

using System.Collections.Concurrent;
using System.Diagnostics;

// Supply a Native directory and three successive saves plus an unrelated campaign.
// All writes go to freshly created profile and simulation directories.
if (args.Length != 5) throw new ArgumentException("Native folder, three successive saves and a different campaign required.");
string profile = "capture-" + Guid.NewGuid().ToString("N");
var local = new LocalFiles(profile);
var folder = Directory.CreateTempSubdirectory("Chronicle-test-").FullName;
string slot = Path.Combine(folder,"sg00.sav"), temp = Path.Join(folder,"writing.tmp");
var opts = new Preferences(folder,args[0],Recording:true,Backups:true);
var status = new ConcurrentQueue<string>();
var watch = new Recorder(profile,local,opts,status.Enqueue);
int count = 0;
void Check(bool ok,string name) {
    if (!ok) throw new InvalidOperationException(name);
    Console.WriteLine(name);
    count++;
}
async Task Until(Func<bool> test,string name) {
    for (int i=0; i<130 && !test(); i++) await Task.Delay(100);
    Check(test(), name);
}
int Rows() { using var db = new HistoryStore(profile); return db.Snapshots("Test").Count; }
var shelf = new BackupShelf(local,opts);
var timer = Stopwatch.StartNew();
try {
    var initial = SaveParser.Read(args[1],args[0],out var firstHash);
    using (var db = new HistoryStore(profile)) {
        var first = db.Import("Test",initial,firstHash,null,false,true);
        LocalFiles.Write(Recorder.Mapping(local,"sg00.sav"),db.Associate(first.SnapshotId,folder,"sg00.sav"));
    }
    File.Copy(args[1],slot);
    File.Copy(args[2],Path.Join(folder,"last_savegame_backup.sav"));
    watch.Start();
    await Task.Delay(1700);
    Check(Rows()==1 && !local.Pending().Any(),"startup duplicate and game backup");
    var bytes = File.ReadAllBytes(args[2]);
    using(var stream = new FileStream(slot,FileMode.Create,FileAccess.Write,FileShare.None)){
        stream.Write(bytes,0,500);
        await Task.Delay(1200);
        Check(Rows()==1,"partial locked write");
        stream.Write(bytes,500,bytes.Length-500);
    }
    await Until(()=> Rows()==2 && shelf.List().Length==1,"chunked overwrite and archive");
    File.Copy(args[3],temp);
    File.Move(temp,slot,true);
    await Until(()=>Rows()==3 && shelf.List().Length==2,"rename and replacement");
    File.Copy(args[3],slot,true);
    File.Copy(args[4],Path.Join(folder,"sg01.sav"));
    await Until(()=>local.Pending().Count()==1 && Rows()==3,"duplicate and unassociated slot");
    File.Copy(args[4],slot,true);
    await Until(()=>local.Pending().Count()==2 && Rows()==3,"new campaign in used slot");
    var old=File.ReadAllBytes(args[1]);
    // Change only the slot label for an isolated earlier observation.
    old[16]=65;
    File.WriteAllBytes(slot,old);
    await Until(()=>local.Pending().Count()==3 && Rows()==3,"earlier record held for review");
    File.Delete(slot);
    Directory.Move(folder,folder+"-away");
    watch.Reconcile();
    await Until(()=>status.Any(s=>s.StartsWith("Waiting")),"disconnected folder");
    Directory.Move(folder+"-away",folder);
    File.Copy(args[3],slot);
    watch.Reconcile();
    await Task.Delay(1800);
    Check(Rows()==3,"resume and reconciliation");
    var proc=Process.GetCurrentProcess();
    var start=proc.TotalProcessorTime;
    await Task.Delay(2500);
    proc.Refresh();
    Console.WriteLine($"Idle CPU {(proc.TotalProcessorTime-start).TotalMilliseconds:F1} ms / 2500, managed host WS {proc.WorkingSet64/1048576d:F1} MiB");
} finally { await watch.DisposeAsync(); }
File.Copy(args[4],Path.Join(folder,"sg02.sav"));
await Task.Delay(950);
Check(local.Pending().Count()==3,"full stop");
var copies=shelf.List(true);
Check(copies.Length==2 && copies.All(e=>e.Status=="Verified"),"verified copies");
var outbox=Directory.CreateDirectory(Path.Join(local.Home,"Export")).FullName;
string recovered=shelf.Export(copies[0],outbox);
Check(File.ReadAllBytes(recovered).SequenceEqual(File.ReadAllBytes(args[3])),"byte for byte export");
try {shelf.Export(copies[0],outbox);throw new Exception();}catch(IOException){Check(true,"no overwrite");}
try {shelf.Export(copies[0],folder);throw new Exception();}catch(IOException){Check(true,"no live folder export");}
shelf.Protect(copies[0],true);
try {shelf.Remove(copies[0]);throw new Exception();}catch(InvalidOperationException){Check(true,"protected");}
File.WriteAllBytes(copies[1].File,[1]);
Check(shelf.Verify(copies[1]).Status=="Damaged","damage");
File.Delete(copies[1].File);
Check(shelf.Verify(copies[1]).Status=="Missing","missing");
File.WriteAllText(Path.ChangeExtension(copies[1].File,".json"),"{");
Check(!shelf.Verify(copies[1]).Managed,"bad metadata");
File.Delete(Path.Join(Path.GetDirectoryName(local.Home),"history-"+profile+".db"));
Check(shelf.Verify(copies[0]).Status=="Verified","independent of database");
Console.WriteLine($"{count} checks in {timer.Elapsed.TotalSeconds:F1}s");
// These directories were created with unpredictable names exclusively for this run.
Directory.Delete(folder,true);
Directory.Delete(local.Home,true);
