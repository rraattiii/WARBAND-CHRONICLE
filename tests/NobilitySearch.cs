#!/usr/bin/env dotnet
#:property PublishAot=false
#:include ../Core/Noble.cs
#:include ../Desktop/RegisterFilter.cs

using WarbandChronicle;

static NobleRow Row(int troop, string id, string name) =>
    new(new Noble(troop, id, name, "lord", 1, "North", null, 2, null, null,
        null, null, null, null, null, null), null, null);

NobleRow[] rows = [
    Row(1, "trp_kingdom_1_lord", "King Rowan"),
    Row(2, "trp_kingdom_1_pretender", "Lady Ash"),
    Row(3, "trp_knight_2_1", "The Winter King")
];

void Check(string query, params int[] expected)
{
    var filter = new RegisterFilter { Search = query, Faction = null, Sort = 0, Descending = false };
    var actual = filter.Apply(rows).Select(r => r.Noble.TroopId).Order().ToArray();
    if (!actual.SequenceEqual(expected))
        throw new Exception($"Query '{query}' expected [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}].");
}

Check("  kInG  ", 1, 3);
Check("kingdom");
Check("pretender");
Check("Ash", 2);
Check(" TRP_KINGDOM_1 ", 1, 2);
Check("trp_knight_2_1", 3);
Check("  ", 1, 2, 3);
Console.WriteLine("Nobility search passed all seven checks.");
