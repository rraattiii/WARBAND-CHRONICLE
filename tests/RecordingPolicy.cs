#!/usr/bin/env dotnet
#:property PublishAot=false
#:property AssemblyName=Chronicle
#:property NuGetAudit=false
#:project ../Core/Chronicle.Core.csproj

// Read-only inputs. Every slot, interrupted write and receipt is private to this run.
if(args.Length!=4)throw new ArgumentException("Native folder followed by three successive saves");
var id="policy-"+Guid.NewGuid().ToString("N");
var local=new LocalFiles(id);
string folder=Directory.CreateTempSubdirectory("chronicle-policy-").FullName;
string path=Path.Join(folder,"sg00.sav");
var messages=new List<string>();
int checks=0;
void Check(bool ok,string label){
    if(!ok)throw new Exception(label);
    Console.WriteLine(label);
    checks++;
}
async Task<Capture> Copy(int number){
    File.Copy(args[number],path,true);
    return await Capture.Take(local,path,args[0],default);
}
int Count(){
    using var store=new HistoryStore(id);
    return store.Snapshots("Trials").Count;
}
SlotLink link;
using(var first=await Copy(1))
using(var store=new HistoryStore(id)){
    var row=store.Import("Trials",first.Save,first.Hash,null,false,true);
    link=store.Associate(row.SnapshotId,folder,first.Slot);
}
var strict=new Preferences(folder,args[0],Recording:true){Follow=link};
var automatic=strict with{AutoContinue=true};
var later=SaveParser.Read(args[2],args[0]);
bool Eligible(ParsedSave candidate,long? observed=1,bool auto=true,bool known=false)=>
    Recorder.CanContinue(auto,observed,1,100,candidate,link.Key,later.Player,known);
var day105=later with{RawGameTime=105};
Check(!Eligible(day105,auto:false),"Day 100 to 105 strict policy holds both possible histories");
Check(Eligible(day105),"Opted-in assumption cannot distinguish a hidden day 95 reload");
Check(!Eligible(day105,observed:null),"No automatic continuation across a gap");
Check(!Eligible(day105 with{Player=later.Player+" II"}),"Renamed character");
Check(!Eligible(day105 with{SignatureKey="different"}),"Same name different evidence");
Check(!Eligible(day105 with{RawGameTime=100}),"Equal date distinct content");
Check(!Eligible(day105 with{RawGameTime=99}),"Earlier date");
Check(!Eligible(day105,known:true),"Previously observed content");
Check(!Eligible(day105,observed:2),"Concurrent change to the latest entry");
await using(var watcher=new Recorder(id,local,strict,messages.Add)){
    using(var start=await Copy(1))watcher.CommitOrPreserve(start);
    using(var changed=await Copy(2))watcher.CommitOrPreserve(changed);
    Check(Count()==1 && local.Pending().Count()==1,"Default confirmation preserves a later save");
    using(var duplicate=await Copy(2))watcher.CommitOrPreserve(duplicate);
    Check(local.Pending().Count()==1,"Pending duplicate uses one file");
}
await using(var watcher=new Recorder(id,local,automatic,messages.Add)){
    using(var changed=await Copy(2))watcher.CommitOrPreserve(changed);
    Check(Count()==1 && new LocalFiles(id).Pending().Count()==1,"Pending across restart and interrupted association");
}
// Resolve the strict candidate explicitly before simulating an independent write.
var held=local.Pending().Single();
File.Move(held,Path.Join(folder,"held-copy.sav"));
string blocked=Path.Join(local.Home,"occupied");
File.WriteAllText(blocked,"Occupied");
await using(var watcher=new Recorder(id,local,automatic with{Backups=true,Destination=blocked},messages.Add)){
    using(var start=await Copy(1))watcher.CommitOrPreserve(start);
    using(var changed=await Copy(2))watcher.CommitOrPreserve(changed);
    Check(Count()==2 && local.HasBackupErrors && local.Pending().Count()==1 &&
        messages.Last().Contains("Backup failed"),"History committed, backup failed, retry evidence retained");
    using(var known=await Copy(1))watcher.CommitOrPreserve(known);
    using(var changed=await Copy(3))watcher.CommitOrPreserve(changed);
    Check(Count()==2 && local.Pending().Count()==2,"Earlier hash returning disarms later automatic continuation");
}
using(var store=new HistoryStore(id))
using(var copy=await Copy(2)){
    var row=store.Get(2).Info;
    BackupShelf.Archive(local,strict,copy,row,link.Campaign,copy.Slot);
    local.BackupOutcome(copy.Hash,false);
    Check(!local.HasBackupErrors && new BackupShelf(local,strict).List(true).Single().Status=="Verified","Verified retry clears failure");
}
await using(var watcher=new Recorder(id,local,automatic,messages.Add)){
    using(var old=await Copy(2))watcher.CommitOrPreserve(old);
    using var three=await Copy(3);
    using(var store=new HistoryStore(id))store.Import("Trials",three.Save,three.Hash,null,true);
    watcher.CommitOrPreserve(three);
    using var store2=new HistoryStore(id);
    Check(Count()==3 && store2.RecordingTip(link.Campaign,link.Key)==null,"Manual import racing capture, independent timeline stays independent");
}
var invalid="blocked-"+Guid.NewGuid().ToString("N");
var alternate=new LocalFiles(invalid);
Directory.CreateDirectory(Path.Join(Path.GetDirectoryName(alternate.Home)!,"history-"+invalid+".db"));
await using(var watcher=new Recorder(invalid,alternate,strict,messages.Add)){
    using var item=await Capture.Take(alternate,path,args[0],default);
    watcher.CommitOrPreserve(item);
    Check(watcher.Faulted && LocalFiles.Hash(alternate.Pending().Single())==item.Hash,"History unavailable keeps the stable capture");
}
Check(!local.Load(out _).Recording,"No silent enablement");
Console.WriteLine(checks+" policy checks passed");
