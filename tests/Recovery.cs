#!/usr/bin/env dotnet
#:property PublishAot=false
#:property AssemblyName=Chronicle
#:property NuGetAudit=false
#:project ../Core/Chronicle.Core.csproj

// Run with a Native folder and two different saves. No original is opened for writing.
if(args.Length!=3)throw new ArgumentException("Native folder and two different saves");
string profile="recovery-"+Guid.NewGuid().ToString("N");
var local=new LocalFiles(profile);
var root=Directory.CreateDirectory(local.Home).FullName;
var folder=Directory.CreateDirectory(Path.Join(root,"Slots")).FullName;
var output=Directory.CreateDirectory(Path.Join(root,"Calradia — სამეფო",new string('w',86))).FullName;
var options=new Preferences(folder,args[0],Backups:true);
var shelf=new BackupShelf(local,options);
int count=0;
void Test(bool ok,string why){
    if(!ok)throw new InvalidOperationException(why);
    Console.WriteLine(why);count++;
}
void Refused(Action run,string why){
    try{run();}catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException){
        Test(true,why);return;
    }
    throw new Exception(why);
}
async Task<Capture> CaptureSlot(int i){
    string path=Path.Join(folder,"sg00.sav");
    File.Copy(args[i],path,true);
    return await Capture.Take(local,path,args[0],default);
}
try{
    using var db=new HistoryStore(profile);
    using var first=await CaptureSlot(1);
    using var next=await CaptureSlot(2);
    var a=db.Import("North",first.Save,first.Hash,null,false,true);
    var b=db.Import("South",next.Save,next.Hash,null,false,true);
    var row=db.Get(a.SnapshotId).Info;
    var second=db.Get(b.SnapshotId).Info;
    BackupShelf.Archive(local,options,first,row,1,"sg00.sav");
    var entry=shelf.List().Single();
    bool Matches(string sha)=>shelf.ForSave(sha).StartsWith("Verified backup");
    Test(Matches(first.Hash) && !Matches(next.Hash),"No cross-save success, same slot");
    Test(db.LastRecorded()!.Sha256==next.Hash && db.LastRecorded(first.Hash)!.Id==row.Id,"Independent history lookup");
    local.BackupOutcome(next.Hash,true);
    Test(!Matches(next.Hash) && shelf.ForSave(next.Hash).Contains("failed"),"Recorded despite backup failure");
    BackupShelf.Archive(local,options,next,second,2,"sg01.sav");
    local.BackupOutcome(next.Hash,false);
    var other=shelf.List().Single(e=>e.File!=entry.File);
    File.SetLastWriteTimeUtc(other.File,File.GetLastWriteTimeUtc(entry.File));
    Test(Matches(next.Hash) && Matches(first.Hash),"Identical file timestamps, two matching receipts");
    var bytes=File.ReadAllBytes(entry.File);
    bytes[0]^=1;
    File.WriteAllBytes(entry.File,bytes);
    Test(!Matches(first.Hash) && Matches(next.Hash),"Same-length damage identified by checksum");
    Refused(()=>shelf.Export(entry,output),"Damaged copy cannot be exported");
    File.WriteAllBytes(entry.File,bytes[..32]);
    Test(!Matches(first.Hash),"Truncation");
    File.Delete(entry.File);
    Test(!Matches(first.Hash),"Missing backup");
    File.Copy(first.PathName,entry.File);
    var json=Path.ChangeExtension(entry.File,".json");
    var meta=File.ReadAllBytes(json);
    LocalFiles.Write(json,entry.Record! with {Campaign="Different campaign"});
    Test(!Matches(first.Hash) && shelf.Verify(entry).Status!="Verified","Metadata changed after selection");
    LocalFiles.Write(json,entry.Record! with {Day="unknown",Slot=null!});
    Test(shelf.List().Any(x=>x.Status=="Unreadable" && x.Record==null) && Matches(next.Hash),
        "Bad metadata cannot hide an unrelated backup");
    File.WriteAllBytes(json,meta);
    BackupShelf.Archive(local,options,first,row with {Campaign="Parallel"},3,"sg01.sav");
    File.Delete(entry.File);
    Test(Matches(first.Hash),"Another campaign has an exact verified copy");
    File.SetAttributes(other.File,FileAttributes.ReadOnly);
    string file;
    try { file=shelf.Export(other,output); }
    finally {File.SetAttributes(other.File,FileAttributes.Normal);}
    Test(LocalFiles.Hash(file)==next.Hash,"Read-only source and long Unicode destination");
    Refused(()=>shelf.Export(other,output),"Never replace recovered copy");
    Refused(()=>shelf.Export(other,folder),"No live save destination");
    Refused(()=>shelf.Export(other,file),"Destination is a file");
    Refused(()=>shelf.Export(other,shelf.Folder),"No recovery into archive");
    var stopped=Path.Join(output,"stopped.sav");
    foreach(bool full in new[]{true,false}) {
        Refused(()=>BackupShelf.Copy(other.File,stopped,next.Hash,(_,stream)=>{
            stream.WriteByte(1);
            if(full)throw new IOException("Simulated full destination",unchecked((int)0x80070070));
            throw new UnauthorizedAccessException("Write permission lost");
        }),full?"Disk full after partial write":"Read-only destination simulation");
        Test(!File.Exists(stopped) && !Directory.EnumerateFiles(output,"*.part").Any() && Matches(next.Hash),
            "Partial output removed, source still verified");
    }
    string part=Path.Join(output,"abandoned.part");
    File.WriteAllBytes(part,[1,2]);
    var after=new BackupShelf(new LocalFiles(profile),options);
    Test(after.Verify(other).Status=="Verified" && File.Exists(part),"Restart with an interrupted export");
    using(var held=await CaptureSlot(1))held.Preserve(local);
    var waiting=local.Pending().Single();
    Test(local.OriginalSlot(waiting)=="sg00.sav","Review restores slot name");
    Refused(()=>local.CheckPending(waiting,next.Hash),"Reject different content behind waiting name");
    File.WriteAllBytes(waiting,[0]);
    await using(var watch=new Recorder(profile,local,options,_=>{})){
        using var copy=await CaptureSlot(1);
        watch.CommitOrPreserve(copy);
    }
    Test(local.HasQuarantine && LocalFiles.Hash(waiting)==first.Hash,"Recover exact bytes, retain changed file separately");
    Test(!new ReviewUsage(79,0).NearLimit && new ReviewUsage(80,0).NearLimit &&
        new ReviewUsage(1,420L*1024*1024).NearLimit,"Warning at eighty percent by count or size");
    Test(new ReviewUsage(1,Recorder.ByteLimit).Full && new ReviewUsage(Recorder.ReviewLimit,10).Full,"Both queue limits");
    for(int i=0;i<99;i++)File.WriteAllBytes(Path.Join(local.Inbox,$"sg01-{i:X64}.sav"),[0]);
    await using(var watcher=new Recorder(profile,local,options with {Recording=true},_=>{})){
        watcher.Start();
        for(int i=0;i<40 && !watcher.Full;i++)await Task.Delay(50);
        Test(watcher.Full && !watcher.Connected && local.Usage().Count==100,"Full at startup keeps every file");
    }
    File.Delete(local.Pending().Last());
    await using(var watcher=new Recorder(profile,local,options with{Recording=true},_=>{})){
        watcher.Start();
        for(int i=0;i<50 && !watcher.Connected;i++)await Task.Delay(50);
        Test(watcher.Connected && !watcher.Full,"Restart below capacity");
    }
    Console.WriteLine($"{count} recovery checks passed");
}finally{
    Directory.Delete(root,true);
    File.Delete(Path.Join(Path.GetDirectoryName(root),"history-"+profile+".db"));
}
