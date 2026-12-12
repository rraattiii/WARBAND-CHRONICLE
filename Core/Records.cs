record Lands(int? Personal, string? FirstTown, string? FirstCastle, string? FirstVillage,
    string? Allegiance, bool Rules, bool Marshal, int? Territory, int? Largest, int Total);

sealed partial class HistoryStore
{
    public Lands LandAt(long id)
    {
        using var cmd = Command("""
            SELECT count(p.code),CASE WHEN count(p.lord)=count(p.code) THEN sum(p.lord=0) END,min(CASE WHEN p.lord=0 AND p.kind='Town' THEN p.name END),
            min(CASE WHEN p.lord=0 AND p.kind='Castle' THEN p.name END),
            min(CASE WHEN p.lord=0 AND p.kind='Village' THEN p.name END),
            k.name,k.code='fac_player_supporters_faction' AND k.leader=0,k.marshal=0,
            CASE WHEN count(p.faction_id)=count(p.code) THEN sum(p.faction_id=k.faction_id) END,
            (SELECT count(*) FROM settlements WHERE snapshot_id=$id AND faction_id IS NOT NULL
             GROUP BY faction_id ORDER BY count(*) DESC LIMIT 1)
            FROM snapshots s LEFT JOIN kingdoms k ON k.snapshot_id=s.id AND k.state=0 AND k.faction_id=s.player_faction
            LEFT JOIN settlements p ON p.snapshot_id=s.id WHERE s.id=$id GROUP BY s.id
            """);
        cmd.Parameters.AddWithValue("$id",id);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) throw new InvalidDataException();
        string? Name(int i) => r.IsDBNull(i) ? null : r.GetString(i);
        int? Number(int i) => r.IsDBNull(i) ? null : r.GetInt32(i);
        return new(Number(1),Name(2),Name(3),Name(4),Name(5),Number(6)==1,Number(7)==1,
            Number(8),Number(9),Number(1)==null ? 0 : r.GetInt32(0));
    }
}

record Distinction(int Position, string Label, string Value, string Category);

sealed record Records(Snapshot[] Path, Lands[] Realms, Distinction[] Firsts, Distinction[] Best)
{
    public static Records Read(string? profile, Snapshot[] path, CancellationToken stop = default)
    {
        using var db = new HistoryStore(profile);
        return Calculate(path,path.Select(s=>{stop.ThrowIfCancellationRequested();return db.LandAt(s.Info.Id);}).ToArray());
    }

    public static Records Calculate(Snapshot[] path,Lands[] places)
    {
        if (path.Length == 0 || path.Length != places.Length) throw new ArgumentException();
        var events = new List<Distinction>();
        var found = new HashSet<string>();
        var records = new Dictionary<string,(long Value,Distinction Item)>();
        for (int i=0; i<path.Length; i++) {
            var s=path[i];
            var info=s.Info;
            var prev=i==0 ? null : path[i-1].Info;
            if (prev!=null && (info.ParentId!=prev.Id || info.Campaign!=prev.Campaign || info.GameTicks<prev.GameTicks))
                throw new InvalidDataException("The records belong to different timelines.");
            var land=places[i];
            void First(string group,string label,string? value) {
                if (value!=null && found.Add(label)) events.Add(new(i,label,value,group));
            }
            void Peak(string label,long? value,bool low=false) {
                if (value is long x && (!records.TryGetValue(label,out var old) || (low ? x<old.Value : x>old.Value)))
                    records[label]=(x,new(i,label,x.ToString("N0",System.Globalization.CultureInfo.InvariantCulture),"Records"));
            }
            First("Personal","Earliest save",info.Player);
            First("Army","Recruits",s.Stacks.FirstOrDefault(t=>!t.IsPrisoner && t.Count>0 && t.Name.EndsWith(" Recruit",StringComparison.Ordinal))?.Name);
            First("Army","Companion",s.Stacks.FirstOrDefault(t=>!t.IsPrisoner && t.Count>0 && t.Id.StartsWith("trp_npc",StringComparison.Ordinal)
                && int.TryParse(t.Id.AsSpan(7),out int n) && n is >=1 and <=16)?.Name);
            if (info.PrisonerCount>0) First("Army","Prisoners",info.PrisonerCount.ToString());
            if (info.Level>prev?.Level) First("Personal","Level increase",info.Level.ToString());
            First("Quests","Completed quest",s.QuestStates.FirstOrDefault(q=>q.State=="completedSuccessfully")?.Title);
            First("Quests","Failed quest",s.QuestStates.FirstOrDefault(q=>q.State=="failed")?.Title);
            First("Politics","Kingdom membership",land.Allegiance);
            First("Holdings","Personal village",land.FirstVillage);
            First("Holdings","Personal castle",land.FirstCastle);
            First("Holdings","Personal town",land.FirstTown);
            if (land.Marshal) First("Politics","Marshal",land.Allegiance);
            if (land.Rules) {
                First("Politics","Your kingdom",land.Allegiance);
                if (i>0 && places[i-1].Rules && land.Territory>places[i-1].Territory)
                    First("Politics","Kingdom growth",land.Territory.ToString());
                if (land.Total==180 && land.Territory==land.Total)
                    First("Politics","All 180 settlements under your rule",land.Allegiance);
                Peak("Largest territory under your rule",land.Territory);
            }
            Peak("Highest level",info.Level);
            Peak("Highest experience",info.Experience);
            Peak("Greatest wealth",info.Gold);
            Peak("Lowest wealth",info.Gold,true);
            Peak("Largest company",info.MemberCount);
            Peak("Most prisoners",info.PrisonerCount);
            Peak("Highest weekly wages",info.WeeklyWages);
            Peak("Highest morale",Provisions.Points(info.Morale));
            Peak("Lowest morale",Provisions.Points(info.Morale),true);
            Peak("Highest renown",s.Character?.Renown);
            Peak("Highest honour",s.Character?.Honour);
            Peak("Most personal fiefs",land.Personal);
            Peak("Most settlements in one kingdom",land.Largest);
            if (prev!=null) {
                long growth=info.MemberCount-prev.MemberCount;
                if(growth>0) Peak("Largest company increase",growth);
                if(growth<0) Peak("Largest company decrease",-growth);
                Peak("Largest change in gold",Math.Abs(info.Gold-prev.Gold));
            }
        }
        return new(path,places,events.ToArray(),records.Values.Select(x=>x.Item).ToArray());
    }
}
