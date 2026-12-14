#!/usr/bin/env dotnet
#:property PublishAot=false
#:property RuntimeIdentifier=win-x64
#:property AssemblyName=Chronicle
#:property NuGetAudit=false
#:project ../Desktop/WarbandChronicle.csproj

using WarbandChronicle;

int checks=0;
void Check(bool ok,string reason)
{
    if(!ok)throw new Exception(reason);
    checks++;
}

SnapshotInfo Row(long id,long? parent) =>
    new(id,"Example",parent,new string('A',64),"2026-01-01T00:00:00Z",id,"1257-01-01","12:00","Example",1,0,1,1,0,1,1,0,0,0);
var first=Row(1,null);
var second=Row(2,1);
var third=Row(3,2);
var fourth=Row(4,1);
Check(RecordingCard.ContainingTips([first,second,third],1).Single()==third,"earlier save retains later navigation");
Check(RecordingCard.ContainingTips([first,second,third,fourth],1).Length==2,"shared root requires timeline choice");
Check(RecordingCard.ContainingTips([first,second,third,fourth],2).Single()==third,"isolate branch");

var waiting=new RecordingReport(["waiting"],new(1,10),"Example");
var retry=waiting with {Recorded=first,Retry=true};
var recorded=retry with {Files=[],Usage=default,Retry=false,Protection="Verified backup for this save."};
var blank=new RecordingReport([],default);
const string active="Recording active";
var failure=RecordingCard.For(retry,active,CapturePhase.BackupFailed,true);
Check(failure.Step==RecordingStep.RetryBackup && failure.Identity==retry.Identity,"retry exact entry");
Check(!failure.Explanation.Contains("verified"),"no assurance after failure");
Check(RecordingCard.For(retry with {Retry=false,Failed=true},active,null,true).Step==RecordingStep.Settings,"re-enable backups before retry");
Check(RecordingCard.For(waiting,active,CapturePhase.Review,false).Step==RecordingStep.Review,"review first");
Check(RecordingCard.For(waiting with {Recorded=first},active,CapturePhase.Review,false).Action=="Review copy","duplicate waiting copy");
var success=RecordingCard.For(recorded,active,CapturePhase.Imported,false);
Check(success.Step==RecordingStep.History && success.Explanation.Contains(recorded.Protection),"show checked proof");
Check(RecordingCard.For(recorded with {Protection="Missing"},active,CapturePhase.Duplicate,false).Explanation.EndsWith("Missing"),"no stale assurance");
Check(RecordingCard.For(blank,active,CapturePhase.Watching,false).Identity=="","no unrelated entry");
Check(RecordingCard.For(recorded,active,CapturePhase.BackingUp,false).Step==RecordingStep.Refresh,"in progress");
Check(RecordingCard.For(recorded,"Save folder unavailable",null,false).Step==RecordingStep.ChooseFolder,"no pause when stopped");
Check(RecordingCard.For(recorded,"Recording error",CapturePhase.Unreadable,false).Step==RecordingStep.Settings,"unreadable file");
Check(RecordingCard.For(waiting,"Recording paused",null,false).Step==RecordingStep.Resume,"manual pause");
Check(RecordingCard.For(waiting with {Usage=new(100,5)},"Recording paused",null,false).Step==RecordingStep.Waiting,"full");
Check(RecordingCard.For(retry with {Problem="Unverified"},active,null,true).Step==RecordingStep.Refresh,"unverified copy");
Check(RecordingCard.For(recorded,"Automatic recording off",null,false).Step==RecordingStep.Settings,"recording off");
Console.WriteLine($"{checks} recording presentation checks passed");
