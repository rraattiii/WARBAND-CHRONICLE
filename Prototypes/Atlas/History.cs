using Microsoft.Data.Sqlite;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace WarbandChronicle;

record Sheet(SnapshotInfo Info, Settlement[] Locations, Kingdom[] Kingdoms, Transfer[] Changes)
{
    public Dictionary<string, Settlement> Index { get; } = Locations.ToDictionary(s => s.Code);

    internal static readonly Sheet Empty = new(new SnapshotInfo(0,"",null,"","",0,"","","",0,0,0,0,0,0,0,0,0,0),[],[],[]);

    public static Sheet[] Read(HistoryStore store, string campaign, long? tip)
    {
        var rows=store.Snapshots(campaign);
        if(rows.Count==0) return [];
        var byId=rows.ToDictionary(r=>r.Id);
        var path=CampaignHistory.Lineage(rows,tip);
        List<Sheet> pages=[];
        Sheet? prior=null;
        foreach(long id in path) {
            var places=store.SettlementsAt(id);
            var kingdoms=store.GetRealm(id)?.Kingdoms ?? [];
            var recorded=store.Get(id).Transfers;
            // Share unchanged immutable rows. Missing registers break comparisons.
            if(prior!=null) {
                for(int i=0;i<places.Length;i++) {
                    var old=prior.Index.GetValueOrDefault(places[i].Code);
                    if(old!=null && old==places[i]) places[i]=old;
                }
                if(kingdoms.SequenceEqual(prior.Kingdoms)) kingdoms=prior.Kingdoms;
            }
            var changes=prior==null || recorded==null || places.Length==0 ? [] :
                recorded.Where(c=>(c.Holder!=null || c.Kingdom!=null) && prior.Index.ContainsKey(c.Code)).ToArray();
            prior=new Sheet(byId[id],places,kingdoms,changes);
            pages.Add(prior);
        }
        return pages.ToArray();
    }
}

record Timeline(bool Synthetic, Sheet[] Sheets)
{
    public int[] Events { get; } = Enumerable.Range(0,Sheets.Length)
        .Where(i=>i>0 && Sheets[i].Changes.Length>0).ToArray();
    public int Last=>Sheets.Length-1;

    public int Change(int at,int direction)
    {
        int index=Array.BinarySearch(Events,at);
        int next=index<0 ? ~index+(direction<0 ? -1 : 0) : index+direction;
        if(next>=0 && next<Events.Length) return Events[next];
        return direction<0 ? 0 : at;
    }
}

// Both histories go through Chronicle's normal SQLite read path. Only disposable
// profiles are ever handed to HistoryStore, which may run migrations on open.
record Preview(Timeline Demo, Timeline Real)
{
    static T Temporary<T>(Action<string>? prepare, Func<HistoryStore, T> work)
    {
        string profile = "atlas-" + Guid.NewGuid().ToString("N");
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Warband Chronicle");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, $"history-{profile}.db");
        try {
            prepare?.Invoke(path);
            using var store = new HistoryStore(profile);
            return work(store);
        } finally {
            foreach (var suffix in new[] { "", "-journal", "-shm", "-wal" }) File.Delete(path + suffix);
        }
    }

    public static Preview Load(string? database, string? campaign, long? tip)
    {
        if(database==null) return new(new(true,[]),new(false,[]));
        void Backup(string copy)
        {
            using var source = new SqliteConnection(new SqliteConnectionStringBuilder {
                DataSource = database, Mode = SqliteOpenMode.ReadOnly, Pooling = false
            }.ToString());
            using var destination = new SqliteConnection(new SqliteConnectionStringBuilder {
                DataSource = copy, Pooling = false
            }.ToString());
            source.Open();
            destination.Open();
            source.BackupDatabase(destination);
        }

        var saves = Temporary(Backup, store => {
            var campaigns = store.Campaigns();
            if(campaigns.Count==0) return Array.Empty<Sheet>();
            if (campaign == null && campaigns.Count != 1)
                throw new ArgumentException("Please select a campaign with --campaign.");
            return Sheet.Read(store, campaign ?? campaigns.Single().Campaign, tip);
        });
        var seed=saves.FirstOrDefault(s=>s.Kingdoms.Length>0 && s.Locations.Length>0);
        var demo=seed==null ? [] : Temporary(null, store => Example(store,seed));
        return new(new(true, demo), new(false, saves));
    }

    static double Distance(Settlement a, Settlement b) =>
        Math.Pow(a.X!.Value - b.X!.Value, 2) + Math.Pow(a.Y!.Value - b.Y!.Value, 2);

    // A fictional campaign seeded from the opening geography and distribution
    // of control. Never append these snapshots to a copy of the real campaign.
    static Sheet[] Example(HistoryStore store, Sheet first)
    {
        const string label = "Synthetic atlas";
        var lands = first.Locations.Where(s => s.X != null && s.Y != null && s.FactionId != null).Select(s => s with {
            Roster = null, Garrison = null, Prisoners = null, Rents = null, Tariffs = null, Buildings = null,
            Status = null, Relation = null, Prosperity = null, EnterpriseProduct = null,
            OwnerName = s.Lord == 0 ? "Aldric" : s.OwnerName
        }).ToDictionary(s => s.Code);
        var original = new Dictionary<string, Settlement>(lands);
        var towns = lands.Values.Where(s => s.Kind == "Town").OrderBy(s => s.Code, StringComparer.Ordinal).ToArray();
        if (towns.Length < 4 || towns.Select(t => t.FactionId).Distinct().Count() < 2)
            return [];

        var state = new RealmState(0, "Aldric", first.Kingdoms, [], []);
        var character = new CharacterStats(0,0,0,0,0,0,0,null,null,null,null,[]);
        long? parent = null;
        int step = 0;
        void Record()
        {
            string day = new DateTime(1257, 5, 3).AddDays(step * 7).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var native = new NativeState(day, "12:00", true, 1, true, 0, 0, 0, 0, 0, 0, 0, [], [],
                character, [], state, lands.Values.ToArray());
            var save = new ParsedSave("synthetic",0,0,0,label,"Aldric",1,0,(ulong)step * 168 * NativeReader.TicksPerHour,
                new(12,0,0,0,1257),"",native,0,0);
            // Synthetic identities live only in this throwaway database.
            string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(label + day)));
            parent = store.Import(label, save, key, parent, false).SnapshotId;
            step++;
        }

        Settlement[] District(Settlement town) => original.Values.Where(s => s.Code == town.Code ||
            s.BoundCode == town.Code || (s.Kind == "Castle" && s.FactionId == town.FactionId &&
            Distance(s, town) < 24 * 24 && towns.MinBy(t => Distance(s, t)) == town)).ToArray();

        void Shift(Settlement town, int lord, string name)
        {
            var neighbour = towns.Where(t => t.FactionId != town.FactionId).MinBy(t => Distance(t, town))!;
            var core = District(town).Select(s => s.Code).ToHashSet();
            foreach (var place in original.Values.Where(s => core.Contains(s.Code) || core.Contains(s.BoundCode ?? "")))
                lands[place.Code] = place with { FactionId = neighbour.FactionId, Kingdom = neighbour.Kingdom,
                    OwnerCode = $"demo_{lord}", OwnerName = name, Lord = lord };
        }

        Record();
        var centre = towns.MinBy(s => s.X * s.X + s.Y * s.Y)!;
        var west = towns.Where(t => t != centre).MinBy(s => s.X)!;
        var east = towns.Where(t => t != centre && t != west).MaxBy(s => s.X)!;
        var north = towns.Where(t => t != centre && t != west && t != east).MaxBy(s => s.Y)!;
        Shift(centre, 9001, "Lord Rowan"); Record();
        Shift(west, 9002, "Lady Alis"); Record();
        // Holder-only transfer. Political colours must remain unchanged.
        lands[centre.Code] = lands[centre.Code] with { Lord = 9003, OwnerCode = "demo_9003", OwnerName = "Lord Edric" };
        Record();
        Shift(north, 9004, "Lord Beran"); Record();
        Shift(east, 9005, "Lady Merle"); Record();
        foreach (var place in lands.Values.Where(s => s.Lord is 9001 or 9003).ToArray()) lands[place.Code] = original[place.Code];
        Record();
        return Sheet.Read(store, label, parent);
    }
}
