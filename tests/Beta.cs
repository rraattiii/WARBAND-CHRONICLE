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
Console.WriteLine($"{passed} beta checks passed");
