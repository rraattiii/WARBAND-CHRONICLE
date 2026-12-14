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
Recorder? watch=null;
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
        opts=opts with {Follow=db.Associate(first.SnapshotId,folder,"sg00.sav"),AutoContinue=true};
        watch=new Recorder(profile,local,opts,status.Enqueue);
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
} finally { if(watch!=null)await watch.DisposeAsync(); }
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
// Reconciliation after a stop must pick up a valid new file, never a malformed one.
var resumed=new Recorder(profile,local,opts,status.Enqueue);
try {
    resumed.Start();
    await Until(()=>local.Pending().Count()==4,"reconciliation after pause");
    File.WriteAllBytes(Path.Combine(folder,"sg03.sav"),[1,2,3]);
    var bad=File.ReadAllBytes(args[1]);
    bad[8]=42;
    File.WriteAllBytes(Path.Combine(folder,"sg04.sav"),bad);
    for(int i=0;i<8;i++) File.Copy(args[i%2+2],Path.Combine(folder,"sg05.sav"),true);
    resumed.Reconcile();
    await Until(()=>status.Count(s=>s.Contains("could not be recorded"))>=2,"truncated and unsupported saves");
    Check(Rows()==3 && local.Pending().Count()==4,"rapid duplicates and invalid input");
} finally {await resumed.DisposeAsync();}
LocalFiles.Write(local.Settings,opts);
Check(local.Load(out bool damaged).Recording && !damaged,"atomic preferences");
File.WriteAllText(local.Settings,"bad");
Check(!local.Load(out damaged).Recording && damaged,"damaged preferences disabled");
var occupied=Path.Combine(local.Home,"file");
File.WriteAllText(occupied,"outside");
try {new BackupShelf(local,opts with {Destination=occupied}).CheckFolder(folder);throw new Exception();}
catch(IOException){Check(true,"watch boundary");}
using(var db = new HistoryStore(profile)) {
    var last=db.Get(3).Info;
    var copy=SaveParser.Read(args[3],args[0],out var sha);
    var unrelated=SaveParser.Read(args[4],args[0],out var otherHash);
    var linked=db.Associate(3,folder,"sg00.sav");
    try {db.Import("Test",unrelated,otherHash,3,false,recordingKey:linked.Key);throw new Exception();}
    catch(InvalidOperationException){Check(true,"identity mismatch");}
    db.Import("Parallel",copy,sha,null,false,true);
    Check(db.RecordingTip(linked.Campaign,linked.Key)==null,"identical names and keys do not merge");
    var matches=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>{
        using var other=new HistoryStore(profile);
        return other.Import("Parallel",unrelated,otherHash,null,true).Imported;
    })));
    Check(matches.Count(x=>x)==1,"simultaneous imports");
    var synthetic=opts with {Destination=local.Home+"/Retention",Keep=10};
    var managed=new BackupShelf(local,synthetic);
    for(int i=1;i<=13;i++){
        var path=Path.Join(local.Home,Guid.NewGuid()+".part");
        var data=File.ReadAllBytes(args[3]);
        data[16]=(byte)(65+i);
        File.WriteAllBytes(path,data);
        var save=SaveParser.Read(path,args[0],out var digest);
        using var c=new Capture(path,save,digest,"sg00.sav");
        BackupShelf.Archive(local,synthetic,c,last with {Id=i,Sha256=digest},2,"sg00.sav",i==2?2:1);
        if(i==1)managed.Protect(managed.List().Single(),true);
        if(i==3){
            File.WriteAllText(Path.Join(managed.Folder,"unrelated.txt"),"unrelated");
            File.WriteAllText(Path.Join(managed.Folder,"interrupt.part"),"incomplete");
            BackupShelf.Archive(local,synthetic,c,last with {Id=i,Sha256=digest},2,"sg00.sav",1);
            Check(managed.List().Length==3,"duplicate backup and interrupted temp");
        }
    }
    var kept=managed.List(true);
    Check(kept.Length==12 && kept.Any(x=>x.Protected)&&kept.Any(x=>x.Record?.Root==2)
        && File.Exists(Path.Join(managed.Folder,"unrelated.txt")),"retention, protection and branch roots");
}
File.Delete(Path.Join(Path.GetDirectoryName(local.Home),"history-"+profile+".db"));
Check(shelf.Verify(copies[0]).Status=="Verified","independent of database");
Console.WriteLine($"{count} checks in {timer.Elapsed.TotalSeconds:F1}s");
// These directories were created with unpredictable names exclusively for this run.
Directory.Delete(folder,true);
Directory.Delete(local.Home,true);
