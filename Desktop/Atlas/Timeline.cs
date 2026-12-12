namespace WarbandChronicle;

record Sheet(SnapshotInfo Info, Settlement[] Locations, Kingdom[] Kingdoms, Transfer[] Changes)
{
    public Dictionary<string, Settlement> Index { get; } = Locations.ToDictionary(s => s.Code);

    internal static readonly Sheet Empty = new(new SnapshotInfo(0,"",null,"","",0,"","","",0,0,0,0,0,0,0,0,0,0),[],[],[]);

    public static Sheet[] Read(HistoryStore store, string campaign, long? tip)
    {
        var rows=store.Snapshots(campaign);
        if(rows.Count==0) return [];
        return Read(store, CampaignHistory.Lineage(rows,tip).Select(id=>store.Get(id)));
    }

    // The book has already resolved the branch and loaded its observations.
    public static Sheet[] Read(HistoryStore store, IEnumerable<Snapshot> history)
    {
        List<Sheet> pages=[];
        Sheet? prior=null;
        foreach(var save in history) {
            long id=save.Info.Id;
            var places=store.SettlementsAt(id);
            var kingdoms=store.KingdomsAt(id);
            var recorded=save.Transfers;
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
            prior=new Sheet(save.Info,places,kingdoms,changes);
            pages.Add(prior);
        }
        return pages.ToArray();
    }
}

enum ChangeDisplay { All, Kingdom, Holder, Hidden }

record Timeline(bool Synthetic, Sheet[] Sheets)
{
    public int[] Events { get; } = Enumerable.Range(0,Sheets.Length)
        .Where(i=>i>0 && Sheets[i].Changes.Length>0).ToArray();
    public int Last=>Sheets.Length-1;

    internal int[] Matching(ChangeDisplay display) => display switch {
        ChangeDisplay.Kingdom => Events.Where(i=>Sheets[i].Changes.Any(c=>c.Kingdom!=null)).ToArray(),
        ChangeDisplay.Holder => Events.Where(i=>Sheets[i].Changes.Any(c=>c.Holder!=null)).ToArray(),
        _ => Events
    };

    internal static int Change(int[] events,int at,int direction)
    {
        int index=Array.BinarySearch(events,at);
        int next=index<0 ? ~index+(direction<0 ? -1 : 0) : index+direction;
        if(next>=0 && next<events.Length) return events[next];
        return direction<0 ? 0 : at;
    }
}
