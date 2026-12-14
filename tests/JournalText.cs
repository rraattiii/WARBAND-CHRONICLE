#!/usr/bin/env dotnet
#:property PublishAot=false
#:property AssemblyName=WarbandChronicle
#:property NuGetAudit=false
#:project ../Core/Chronicle.Core.csproj
#:include ../Desktop/Journal.cs
#:include ../Desktop/SettlementRegister.cs
#:include ../Desktop/JournalText.cs
#:include ../Desktop/PlayerMessages.cs

using System.Globalization;
using WarbandChronicle;
using static WarbandChronicle.JournalText;

// The English register must read the same way under other regional settings.
CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
int checks = 0;
void Equal(string? actual, string? expected)
{
    if (actual != expected) throw new Exception($"Expected '{expected}', got '{actual}'.");
    checks++;
}

var info = new SnapshotInfo(1, "Example", null, "", "", 0, "1257-06-09", "11:15", "Aldric",
    12, 21850, 55, 55, 1430, 61, 23, 0, 353, 65);
var character = new CharacterStats(14, 12, 9, 12, 1, 2, 10, 153, 12, 4, [], new float[7]);
TroopStack recruits = new(1, "trp_test", "Swadian Recruit", 6, 0, false);
TroopStack guards = new(2, "trp_guard", "Guard", 17, 0, false);
Quest errand = new(0, "qst_errand", "Deliver a message", 0x100, -1, []);
var first = new Snapshot(info, [recruits, guards], [errand], character, []);
var later = first with { Info = info with { Id = 2, ParentId = 1 } };
Entry Read(Snapshot s) => new(s, first);

Equal(Date(info.CampaignDate), "9 June, 1257");
Equal(Date("1300-02-29"), "29 February, 1300");
Equal(Coins(1), "1 denar");
Equal(Coins(2), "2 denars");
Equal(Coins(1430), "1,430 denars");
Equal(Digits(info.Experience), "21,850");
Equal(Decimal(43.25), "43.25");
Equal(Signed(-1234), "−1,234");
Equal(Signed(1000), "+1,000");
Equal(Signed(null), "—");
Equal(Count(1, "prisoner"), "1 prisoner");
Equal(Count(0, "prisoner"), "0 prisoners");
Equal(Count(3, "prisoner"), "3 prisoners");
Equal(PayEstimate(1430.0 / 365), "Estimated pay at current wages   ·   3.9 weeks");
Equal(PayEstimate(1), "Estimated pay at current wages   ·   1 week");
Equal(PayEstimate(null), "The company draws no weekly wages.");
Equal(new Entry(first, null).Summary(), "Our company numbers 23. Our task is “Deliver a message”.");

var growth = later with {
    Stacks = [recruits with { Count = 18 }, guards],
    Info = later.Info with { MemberCount = 35, Gold = 1310, Experience = 22300, WeeklyWages = 365 }
};
Equal(Read(growth).Heading, "Twelve new recruits");
Equal(Read(growth).Summary(), "We have twelve more Swadian recruits. Our company now numbers 35.");
Equal(Read(growth).Summary(), Read(growth).Summary());
var single = Read(later with { Stacks = [recruits with { Count = 7 }, guards], Info = later.Info with { MemberCount = 24 } });
Equal(single.Heading, "One new recruit");
Equal(single.Summary(), "We have one more Swadian recruit. Our company now numbers 24.");
Equal(Read(later with { Stacks = [guards], Info = later.Info with { MemberCount = 17 } }).Summary(),
    "We have six fewer soldiers in the ranks.");
Equal(Read(later with { Stacks = [recruits, guards with { Count = 18 }], Info = later.Info with { MemberCount = 24 } }).Summary(),
    "Our company has grown to 24.");
Equal(Read(later with { Stacks = [recruits with { Count = 7 }, guards with { Count = 16 }] }).Heading, "Changes in the ranks");
Equal(Read(later with { Info = later.Info with { Gold = 1 } }).Summary(), "Our treasury now holds 1 denar.");
Equal(Read(later with { Info = later.Info with { Gold = 2430 } }).Summary(), "Our treasury now holds 2,430 denars.");
Equal(Read(later with { Info = later.Info with { WeeklyWages = 365 } }).Summary(), "The company costs 365 denars a week.");
Equal(Read(later with { QuestStates = [errand with { Progression = 0x1600 }] }).Summary(), "We completed “Deliver a message”.");
Equal(Read(later with { QuestStates = [errand with { Title = "Deliver a message.", Progression = 0x1a00 }] }).Summary(),
    "We failed “Deliver a message.”");
Equal(Read(later with { QuestStates = [errand with { Progression = 0 }] }).Heading, "Quest journal");
Equal(Standing("Count Rowan", 4), "Count Rowan thinks more highly of us.");
Equal(Standing("Count Rowan", -1), "Our standing with Count Rowan has fallen.");
Equal(Standing("Count Rowan", null), null);
Equal(Standing("Count Rowan", 0), null);

var war = new RealmChange("warBegan", "North and South went from peace to war.", 1, 2);
var peace = new RealmChange("peaceEstablished", "North and South are no longer at war.", 1, 2);
Equal(Read(later with { Politics = [war] }).Summary(), "North and South are now at war.");
Equal(Read(later with { Politics = [peace] }).Summary(), "North and South are no longer at war.");
var truce = new RealmChange("truceBegan", "North and South now have a truce.", 1, 2);
var armistice = Read(later with { Politics = [peace, truce] });
Equal(armistice.Heading, "End of a war");
Equal(armistice.Summary(), "North and South now have a truce.");
Equal(Read(later with { Politics = [peace, truce with { Other = 3, Text = "North and East now have a truce." }] }).Summary(),
    "North and South are no longer at war.");
Equal(Politics(truce), "North and South now have a truce.");
Equal(Politics(new("playerFactionChanged", "Player allegiance changed from North to South.", 1, 2)),
    "Our allegiance changed from North to South.");
Equal(Politics(new("marshalChanged", "North · Marshal changed from Lord Oak to Vacant.", 1)),
    "North · Lord Oak is no longer marshal and the post is vacant.");
Equal(Read(growth with { Politics = [war] }).Summary(), "We have twelve more Swadian recruits. North and South are now at war.");
Equal(Politics(new("marshalChanged", "Kingdom of Ash · Marshal changed from Vacant to Lord Oak.", 1)),
    "Lord Oak is now marshal of the Kingdom of Ash.");
Equal(Politics(war with { Text = "An older record." }), "An older record.");
Equal(Read(later with { Character = null }).Summary(), "We have only a partial record for comparison.");
Equal(new Entry(later, first with { Politics = null }).Summary(), "We have only a partial record for comparison.");
Equal(Read(later with { Character = character with { Skills = null } }).Summary(), "We have only a partial record for comparison.");
Equal(Read(later with { Info = later.Info with { PartyLimit = 71 } }).Summary(), "Our company can now number up to 71.");
Equal(Read(later).Summary(), "Nothing of note in the ledger since our last entry.");
Equal(PlayerMessages.Import(new ArgumentException("No matching SHA-256 in this campaign. Nothing was imported.")),
    "This file doesn’t match a save in this campaign. Choose the original file.");
Equal(PlayerMessages.Import(new ArgumentException("Save predates its parent. Use an earlier --after ID or --root.")),
    "This save is older. Choose an earlier save to continue from, or start a new timeline.");
Equal(PlayerMessages.Import(new EndOfStreamException()), "This save is incomplete. Choose another save or a backup.");
Equal(PlayerMessages.Import(new InvalidDataException("Truncated record")), "This save is incomplete. Choose another save or a backup.");
Equal(PlayerMessages.History(new InvalidDataException("Unsupported history database version. No changes made.")),
    "This version of Chronicle can’t open that history. The records are unchanged. Try the version that created it or a newer one.");

// A fief belongs to a person, even if its controlling kingdom does not change.
var elm = new Settlement("p_village_9", "Elm", "Village", 2, "North", -1, null, null, 39, -5,
    "Normal", "p_town_1", "Oak", 0, 0, null, null, null, null, 6, 0, null);
var owned = elm with { Lord = 0, OwnerCode = "trp_player", OwnerName = "Aldric" };
var oak = elm with { Kind = "Town", Code = "p_town_1", Name = "Oak", Status = "No siege",
    BoundCode = null, BoundName = null, Lord = 5, OwnerCode = "trp_lord", OwnerName = "Count Rowan" };
var taken = oak with { FactionId = 3, Kingdom = "South", Status = "Under siege", Garrison = 80 };
var raided = owned with { Status = "Being raided", BoundCode = "p_castle_3", BoundName = "Birch",
    Relation = 6, Buildings = 2, Prosperity = 61 };
var unknown = elm with { Lord = null, Relation = null, Prosperity = null, Garrison = null };
var transfers = Transfer.Between([elm, oak], [taken, owned]);
var old = first with { Transfers = [] };
Entry With(Transfer[] items) => new(later with { Transfers = items }, old);
Equal(With(transfers).Summary(), "We now hold Elm. Oak now belongs to South.");
Equal(With(transfers).Heading, "Our fiefs");
Equal(With(Transfer.Between([oak], [taken])).Heading, "Oak changed kingdoms");
Equal(With(Transfer.Between([oak], [oak with { Lord = -1, OwnerCode = null, OwnerName = null }])).Heading,
    "The holding at Oak");
Equal(With(Transfer.Between([oak], [oak with { Lord = 7, OwnerCode = "trp_birch", OwnerName = "Lady Birch" }])).Heading,
    "A new holder for Oak");
Equal(Transfer.Between([oak], [oak with { Kingdom = "New name" }]).Length.ToString(), "0");
var towns = new[] { oak, oak with { Code = "p_town_2", Name = "Ash" }, oak with { Code = "p_town_3", Name = "Lime" } };
var several = With(Transfer.Between(towns, towns.Select(t => t with { FactionId = 3, Kingdom = "South" })));
Equal(several.Heading, "Oak changed kingdoms");
Equal(several.Summary(), "Oak now belongs to South. Two other settlements changed allegiance.");
Equal(With(Transfer.Between([owned], [elm])).Summary(), "We no longer hold Elm.");
Equal(With(Transfer.Between([oak], [taken])).Summary(), "Oak now belongs to South.");
Equal(With(Transfer.Between([oak with { Lord = -1, OwnerName = null, OwnerCode = null }], [oak])).Summary(),
    "Count Rowan now holds Oak.");
Equal(With(Transfer.Between([elm, oak], [owned, oak with { Lord = 0, OwnerCode = "trp_player", OwnerName = "Aldric" }])).Summary(),
    "We hold two new fiefs.");
var newEstate = owned with { FactionId = 3, Kingdom = "The Reed Coast" };
var ours = With(Transfer.Between([elm, oak], [taken, newEstate]));
Equal(ours.Heading, "We now hold Elm");
Equal(ours.Summary(), "The village came under the rule of the Reed Coast. Oak also changed allegiance.");
Equal(With(Transfer.Between(towns, [taken, towns[1] with { FactionId = 7, Kingdom = "West" },
    towns[2] with { FactionId = 3, Kingdom = "South" }])).Summary(),
    "Oak now belongs to South and Ash to West. Lime also changed allegiance.");
var newLord = taken with { Lord = 7, OwnerCode = "trp_birch", OwnerName = "Lady Birch" };
Equal(With(Transfer.Between([oak], [newLord])).Summary(), "Oak now belongs to South. Lady Birch now holds Oak.");
Equal(With(Transfer.Between([oak, elm], [newLord, elm with { FactionId = 3, Kingdom = "South" }])).Summary(),
    "Oak now belongs to South. Elm also changed allegiance. Lady Birch now holds Oak.");
Equal(With(Transfer.Between([oak, elm], [taken, elm with { Lord = 7, OwnerCode = "trp_birch", OwnerName = "Lady Birch" }])).Summary(),
    "Oak now belongs to South. Lady Birch now holds Elm.");
Equal(With(Transfer.Between([oak], [taken with { Kingdom = "Kingdom of Ash" }])).Summary(),
    "Oak now belongs to the Kingdom of Ash.");
Equal(With(Transfer.Between([oak], [oak with { Lord = -2, OwnerCode = null, OwnerName = null }])).Summary(),
    "Oak has no confirmed holder.");
Equal(Transfer.Between([unknown], [owned]).Length.ToString(), "0");
Equal(Transfer.Between([owned], [unknown]).Length.ToString(), "0");
Equal(Transfer.Between([owned], [raided]).Length.ToString(), "0");
Equal((elm with { Lord = -2 }).Ownership, "Reserved");
Equal((elm with { Lord = -3 }).Ownership, "Declined");
Equal(unknown.Wealth, null);
Equal(elm.Wealth, "Poor");
Equal(raided.Wealth, "Rich");
Equal(string.Join(" / ", SettlementText.Changes(owned, raided)),
    "Bound to   Oak → Birch / Normal → Being raided / Prosperity   39 → 61 / Relation   -5 → 6 / Mill now listed");
Equal(SettlementText.Changes(raided, owned with {Status = "Recovering"})[1], "Being raided → Recovering");
Equal(SettlementText.Changes(raided with { Status = "Recovering" }, owned)[1], "Recovering → Normal");
Equal(string.Join(" / ", SettlementText.Changes(oak, taken)),
    "Kingdom   North → South / No siege → Under siege / Garrison   6 → 80");
Equal(SettlementText.Changes(taken, oak)[1], "Under siege → No siege");
Equal(SettlementText.Changes(elm, unknown).Count.ToString(), "0");
var filter = new SettlementFilter();
string Find() => string.Join(",", filter.Apply([raided, taken],transfers).Select(s => s.Name));
filter.Search = "village_9";
Equal(Find(), "");
filter.Search = "eLM";
Equal(Find(), "Elm");
filter.Search = "";
foreach (string key in SettlementFilter.Orders) {
    filter.Order = key;
    Equal(Find(), key is "Relation" or "Prosperity" ? "Oak,Elm" : "Elm,Oak");
}
filter.Order = "Garrison";
filter.Descending = true;
Equal(Find(), "Oak,Elm");
filter.Descending = false;
filter.Faction = 3;
Equal(Find(), "Oak");
filter.Faction = null;
foreach (var (group, expected) in new[] { ("Villages","Elm"), ("Towns","Oak"), ("Castles",""),
         ("Player-owned","Elm"), ("New owners","Elm"), ("Raided villages","Elm"), ("Under siege","Oak"),
         ("Unassigned",""), ("Changed hands","Elm,Oak") }) {
    filter.Group = group;
    Equal(Find(), expected);
}
Console.WriteLine($"Journal wording and formatting passed {checks} checks.");
