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
Console.WriteLine($"{passed} beta checks passed");
