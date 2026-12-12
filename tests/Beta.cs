#!/usr/bin/env dotnet
#:property PublishAot=false
#:property AssemblyName=Chronicle
#:property NuGetAudit=false
#:project ../Core/Chronicle.Core.csproj

int passed = 0;
void Check(bool ok, string what)
{
    if (!ok) throw new Exception(what);
    passed++;
}
Check(Provisions.Points(.91999996f) == 92 && Provisions.Points(.01f) == 1, "scale");
Check(Provisions.Points(null) == null && Provisions.Points(float.NaN) == null &&
    Provisions.Points(1.1f) == null && Provisions.Points(-1) == null, "unknown morale");
var stores = new Provisions([new("a","A",0,14,5), new("a","A",0,1,5), new("b","B",41,24,2)], 0);
Check(stores is { Total: 15, Variety: 1, FoodBonus: 7 }, "partial stacks, rotten and variety");
Check((stores with { Unknown = 1 }).Total == null && new Provisions([],0).Total == 0, "unknown vs empty");
Check(stores.Days(0) == null && stores.Days(1) == 8.75 && stores.Days(99999) < 1, "meal rate");
Noble Lord(int id) => new(id,"person"+id,"Иван","lord",14,"Дом",false,2,42,0,0,1,0,false,null,null);
var village = new Settlement("place1","Greenfield","Village",14,"Дом",2,"person2","Иван",null,null,
    null,null,null,null,null,null,null,null,null,null,null,null);
var roll = new Register(2,true,[new(Lord(1),0,14),new(Lord(2),0,14)],null,null);
var council = Council.Build(new(14,"house","Дом",0,false,0,0,1),roll,
    [village,village with { Code="place2", Lord=null, OwnerCode=null }],roll,[village with { Lord = -1, OwnerCode = null }]);
Check(council.Uncertain && council.Vassals[0].Lands.Length == 0 && council.Vassals[1].Lands.Length == 1 &&
    council.Changes.Single().Contains("landless"),"duplicate names, uncertain owner and previous land");
Snapshot Test(long id,long? parent,long ticks,long prisoners=0) =>
    new(new(id,"Book",parent,"","",ticks,"1258-01-01","12:00","Ren",2,300,36,36,77,45,5,prisoners,1,.87f),
        [],[new(0,"work","Work",prisoners==0?256:2560,0,[])],null,null);
var root=Test(1,null,100);
var later=Test(2,1,120,1);
var fork=Test(3,1,105);
var lands=new Lands(0,null,null,null,null,false,false,null,null,0);
Check(CampaignHistory.Lineage([root.Info,later.Info,fork.Info],3).SequenceEqual([1L,3L]),"reloaded branch");
var future=Records.Calculate([root,later],[lands,lands]);
Check(future.Firsts.Any(x=>x.Label=="Failed quest") && future.Firsts.Any(x=>x.Label=="Prisoners"),"failure and prisoners");
Check(!Records.Calculate([root,fork],[lands,lands]).Firsts.Any(x=>x.Category=="Quests" || x.Category=="Army"),"no future");
Check(SnapshotChanges.Quests(root.QuestStates,later.QuestStates,true).Single().Transition=="failed","observed failure");
try {Records.Calculate([later,fork],[lands,lands]);throw new Exception();}
catch(InvalidDataException){Check(true,"sibling rejection");}
try {CampaignHistory.Lineage([root.Info with{ParentId=1}],1);throw new Exception();}
catch(InvalidDataException){Check(true,"invalid ancestry");}
Check(!LocalFiles.Slot("../a.sav") && !LocalFiles.Slot("last_savegame_backup.sav") &&
    !LocalFiles.Slot("sg0x.sav") && LocalFiles.Slot("SG09.SAV"),"slot boundaries");
Console.WriteLine($"{passed} beta checks passed");
