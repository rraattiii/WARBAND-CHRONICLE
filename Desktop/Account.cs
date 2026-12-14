using System.Text.RegularExpressions;
using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

// These choices live only for the lifetime of the export window.
enum Edition { Chronicle, Complete }
enum Format { Book, Landscape, Portrait, Comparison }

sealed record Sharing(bool Name=false, string Alias="", string Title="", string Subtitle="",
    bool Level=true, bool Money=false, bool Army=true, bool Kingdoms=true, bool Map=true,
    bool Holdings=false, bool Reputation=true, bool Milestones=true, bool Notes=false,
    bool Campaign=false, bool Statistics=true, Edition Edition=Edition.Chronicle,
    bool Journal=true, bool Detail=true);

record Passage(string Key, string Text, int Weight, string? Short=null);
record Leaf(int Index, string Date, string Text, string? Summary=null);

sealed class Account
{
    public Records History { get; }
    public Sharing Show { get; }
    public Sheet Opening { get; }
    public Sheet Closing { get; }
    public Register Nobles { get; }
    public Snapshot[] Path => History.Path;
    public SnapshotInfo Start => Path[0].Info;
    public SnapshotInfo End => Path[^1].Info;
    public Lands Last => History.Realms[^1];
    public bool Fiction { get; }
    public string World => Fiction ? "The Reed Coast" : "Calradia";
    public bool Geography => Show.Map && Closing.Locations.Any(Relief.Located);
    public bool Comparison => Geography && Show.Kingdoms && Path.Length>1 && Opening.Locations.Any(Relief.Located)
        && Opening.Locations.Any(p=>p.FactionId!=null) && Closing.Locations.Any(p=>p.FactionId!=null);
    public readonly Kingdom? Realm;
    public readonly int? Vassals;
    readonly string[] privateNames;
    public string Name => !string.IsNullOrWhiteSpace(Show.Alias) ? Show.Alias.Trim() : Show.Name ? End.Player : "";
    public string Heading => !string.IsNullOrWhiteSpace(Show.Title) ? Safe(Show.Title.Trim()) :
        Name.Length>0 ? Name : Fiction ? "The Reed Coast" : "A Chronicle of Calradia";
    public string Byline => string.Join("   ·   ",new[]{
        !string.IsNullOrWhiteSpace(Show.Title) ? Name : "", Safe(Show.Subtitle.Trim()),
        Show.Campaign ? Safe(End.Campaign) : "" }.Where(t=>t.Length>0));
    public static string Stamp(SnapshotInfo s) => Entry.Date(s)+"  ·  "+s.CampaignTime;
    public string Range => Path.Length==1 ? Stamp(End) : Start.CampaignDate==End.CampaignDate ?
        $"{Entry.Date(End)}   ·   {Start.CampaignTime} – {End.CampaignTime}" : $"{Entry.Date(Start)}   —   {Entry.Date(End)}";
    public int? Active(Sheet sheet) => Show.Kingdoms && sheet.Kingdoms.Length>0 && sheet.Kingdoms.All(k=>k.Active!=null)
        ? sheet.Kingdoms.Count(k=>k.Active==true) : null;

    public static Account Load(string? profile, Snapshot[] path, Sharing choices, bool fiction, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var records=Records.Read(profile,path,token);
        using var store=new HistoryStore(profile);
        var ends=Sheet.Read(store,path.Length==1 ? [path[0]] : new[]{path[0],path[^1]});
        token.ThrowIfCancellationRequested();
        return new(records, choices, ends[0], ends[^1], store.DirectoryAt(path[^1].Info.Id), fiction);
    }

    internal Account(Records records, Sharing choices, Sheet first, Sheet last, Register nobles, bool fiction)
    {
        History=records;
        Show=choices;
        Opening=first;
        Closing=last;
        Nobles=nobles;
        Fiction=fiction;
        if(first.Info.Id!=Start.Id || last.Info.Id!=End.Id || nobles.SnapshotId!=End.Id)
            throw new InvalidDataException("The illustrations must belong to the selected records.");
        privateNames=Show.Name && string.IsNullOrWhiteSpace(Show.Alias) ? [] :
            Path.Select(s=>s.Info.Player).Where(n=>!string.IsNullOrWhiteSpace(n))
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(n=>n.Length).ToArray();
        Realm=last.Kingdoms.FirstOrDefault(k=>k.Active==true && k.IsSupporters && k.Leader==0 && Last.Rules);
        if(Realm!=null && nobles.Recorded)
            Vassals=Council.Build(Realm,nobles,last.Locations,null,null).Vassals.Length;
    }

    // Names can occur in free text, kingdom names and custom place names as well as the heading.
    public string Safe(string text)
    {
        string substitute=Name.Length>0 ? Name : "the chronicler";
        foreach(var original in privateNames) {
            // Short names such as Al would otherwise damage "Calradia" and "allegiance".
            text=original.Length<=3
                ? Regex.Replace(text,@"(?<![\p{L}\p{M}\p{N}])"+Regex.Escape(original)+@"(?![\p{L}\p{M}\p{N}])",
                    _=>substitute,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)
                : text.Replace(original,substitute,StringComparison.OrdinalIgnoreCase);
        }
        return text;
    }
    public bool Unified => Last.Rules && Last.Total==180 && Last.Territory==180 && Realm!=null;
    public string? Allegiance => Show.Kingdoms && Last.Allegiance is string title ? Safe(title) : null;
    public static string Kinds(IEnumerable<Settlement> places)
    {
        var all=places.ToArray();
        return string.Join("   ·   ",new[]{"Town","Castle","Village"}.Select(k=>
            Count(all.Count(p=>p.Kind==k),k.ToLowerInvariant())));
    }
    public string? Caption => !Show.Kingdoms ? null : Unified ? "All 180 settlements under one crown" :
        Last.Rules && Last.Territory is int territory ? Count(territory,"settlement")+" under our rule" :
        Allegiance!=null ? "In the service of "+Allegiance :
        Active(Closing) is int k ? Count(k,"active kingdom")+" in "+World : null;

    public IEnumerable<(string Label,string Value)> Figures()
    {
        if(Show.Level) yield return ("Character level",Digits(End.Level));
        if(Show.Kingdoms && Last.Rules && Last.Territory is int territory)
            yield return ("Kingdom territory",Count(territory,"settlement"));
        if(Show.Holdings && Last.Personal is >0) yield return ("Personal holdings",Count(Last.Personal.Value,"fief"));
        if(Show.Kingdoms && Vassals is int v) yield return ("Vassals",Digits(v));
        if(Show.Army) yield return ("Largest company",Count(Path.Max(s=>s.Info.MemberCount),"member"));
        if(Show.Money) yield return ("Highest balance",Coins(Path.Max(s=>s.Info.Gold)));
        if(Show.Reputation && Path[^1].Character?.Renown is >0 and long renown) yield return ("Renown",Digits(renown));
        int done=Path[^1].QuestStates.Count(q=>q.State=="completedSuccessfully");
        if(Show.Milestones && done>0)yield return ("Quests marked complete",Digits(done));
        if(Show.Army && End.WeeklyWages>0 && Show.Money)yield return ("Weekly wages",Coins(End.WeeklyWages));
        if(Show.Level && End.Experience>0)yield return ("Experience",Digits(End.Experience));
    }

    public static string QuestTitle(string title) => title.Contains('{') ? "An unnamed quest" : title.Trim().TrimEnd('.');
    public static string Troop(string name,long n) => n!=1 && name.EndsWith(" Recruit",StringComparison.Ordinal) ? name+"s" : name;
    public static string WithArticle(long count) => count switch {
        1=>"one",2=>"two",3=>"three",4=>"four",5=>"five",6=>"six",7=>"seven",8=>"eight",9=>"nine",10=>"ten",_=>Digits(count)
    };

    // Build each observation once. Scope keys to the edge and the source record,
    // never to rendered text. Older allegiance rows lack troop IDs, so retain their ordinal.
    public List<Passage> Events(int i,bool complete)
    {
        var result=new List<Passage>();
        var keys=new HashSet<string>();
        void Add(string key,string text,int weight,string? brief=null) {
            if(keys.Add(key)) result.Add(new(key,Safe(text),weight,brief==null?null:Safe(brief)));
        }
        var save=Path[i];
        var now=save.Info;
        if(i==0) {
            if(Show.Army)Add("start","Our first entry finds "+(now.MemberCount==1 ? "one traveller on the road." :
                $"a company of {WithArticle(now.MemberCount)}."),25,now.MemberCount==1 ? "One traveller on the road" : Count(now.MemberCount,"member")+" in the company");
            if(Show.Milestones)foreach(var q in save.QuestStates.Where(q=>q.State=="active").Take(complete?int.MaxValue:1))
                Add("opening/"+q.QuestId,$"In hand · {QuestTitle(q.Title)}.",30,"In hand · "+QuestTitle(q.Title));
            if(Show.Kingdoms && Active(Opening) is int active)
                Add("realms",Count(active,"kingdom")+(active==1?" appears":" appear")+" in the opening record.",12,Count(active,"kingdom")+" on the map");
            return result;
        }
        var previous=Path[i-1];
        var before=previous.Info;
        var entry=new Entry(save,previous);
        var old=History.Realms[i-1];
        var land=History.Realms[i];
        if(Show.Level && now.Level!=before.Level)
            Add("level",$"Our level changed from {before.Level} to {now.Level}.",58,$"Level {before.Level} → {now.Level}");
        if(complete && Show.Level && before.Experience!=now.Experience)
            Add("xp",$"Experience · {Digits(before.Experience)} → {Digits(now.Experience)}",5);
        if(complete && Show.Reputation)
            foreach(var item in entry.Progression.Where(c=>c.Name is "Renown" or "Honour" or "Right to rule"))
                Add("standing/"+item.Name,$"{item.Name} · {Digits(item.Value.Before)} → {Digits(item.Value.After)}",7);
        if(Show.Army) {
            foreach(var change in entry.Troops.Where(c=>c.TroopId!=0)) {
                long delta=change.Count.Delta;
                string text=change.Name+(change.IsPrisoner?" (prisoners)":"")+$" · {Digits(change.Count.Before)} → {Digits(change.Count.After)}";
                if(change.Wounded.Delta!=0)text+=$" · wounded {Digits(change.Wounded.Before)} → {Digits(change.Wounded.After)}";
                bool recruits=delta>0 && !change.IsPrisoner && change.Name.EndsWith(" Recruit",StringComparison.Ordinal);
                if(recruits && !complete)text=$"We now have {WithArticle(change.Count.After)} {Troop(change.Name,change.Count.After)}.";
                Add($"troop/{change.Id}/{change.TroopId}/{change.IsPrisoner}",text,recruits?76:9,
                    recruits ? $"{Digits(change.Count.After)} {Troop(change.Name,change.Count.After)}" : null);
            }
            if(now.MemberCount!=before.MemberCount) Add("party",$"Company strength · {Digits(before.MemberCount)} → {Digits(now.MemberCount)}",44);
            if(Show.Money && now.WeeklyWages!=before.WeeklyWages)Add("pay",$"Weekly wages · {Digits(before.WeeklyWages)} → {Coins(now.WeeklyWages)}",11);
            if(Provisions.Points(now.Morale) is int m && Provisions.Points(before.Morale) is int n && m!=n)
                Add("morale",$"Morale · {n} → {m}",Math.Abs(n-m)>=10?28:4);
        }
        if(Show.Money && before.Gold!=now.Gold)Add("gold",$"The treasury {(now.Gold>before.Gold?"rose":"fell")} by {Coins(Math.Abs(now.Gold-before.Gold))}.",34,
            "Treasury "+Signed(now.Gold-before.Gold)+(Math.Abs(now.Gold-before.Gold)==1?" denar":" denars"));
        if(Show.Milestones)foreach(var q in entry.Quests) {
            if(!complete && q.Before.State==q.After.State)continue;
            string title=QuestTitle(q.Title);
            string text=q.Transition switch {
                "activated"=>$"We took up “{title}”.",
                "completedSuccessfully"=>$"We completed “{title}”.",
                "failed"=>$"We failed “{title}”.",
                _=>$"“{title}” · {q.Before.State} → {q.After.State}."
            };
            if(complete && Show.Money && Show.Army && Show.Kingdoms && Show.Holdings && q.After.Objective is {Length:>0} objective && q.After.Objective!=q.Before.Objective)
                text+=" "+objective;
            Add("quest/"+q.QuestId,text,q.Transition=="completedSuccessfully"?88:42,
                q.Transition=="completedSuccessfully"?"Completed · "+title:q.Transition=="activated"?"Began · "+title:null);
        }
        if(Show.Kingdoms) {
            if(land.Rules && land.Territory is int t && (!old.Rules || old.Territory!=t)) {
                bool all=land.Total==180 && t==180;
                Add("territory",all?"All 180 settlements now stand under one crown.":
                    $"Our kingdom now controls {Count(t,"settlement")}.",all?100:!old.Rules?94:49,
                    all?"All 180 under one crown":Count(t,"settlement")+" under our rule");
            }
            int ordinal=0;
            if(Show.Detail)foreach(var c in save.Politics??[]) {
                var key=$"{c.Kind}/{c.Faction}/{c.Other}";
                if(c.Kind=="allegianceChanged")key+="/"+ordinal++;
                string news=c.Kind=="playerFactionChanged" && old.Allegiance!=null && land.Allegiance==null
                    ? $"We no longer belonged to {old.Allegiance}." : Politics(c);
                // Small ribbons can shorten long faction names. Keep the event visible first.
                string? brief=c.Kind switch {
                    "playerFactionChanged"=>land.Allegiance is string name ? "Allegiance · "+name : "No kingdom allegiance recorded",
                    "warBegan" or "peaceEstablished"=>DiplomaticCaption(c),
                    _=>null
                };
                Add(key,news,c.Kind switch {
                    "playerKingdomAppeared" or "playerFactionChanged"=>80,
                    "warBegan" or "peaceEstablished"=>52,
                    "marshalChanged" or "leaderChanged"=>40,
                    "allegianceChanged"=>12,_=>28 },brief);
            }
        }
        if(Show.Holdings && land.Personal is int f && old.Personal is int former && f!=former)
            Add("fiefs",$"Our personal holdings changed from {former} to {Count(f,"fief")}.",70);
        if(complete && Show.Detail)foreach(var t in save.Transfers??[]) {
            var parts=new List<string>();
            if(Show.Kingdoms && t.Kingdom!=null)parts.Add("Control · "+t.Kingdom);
            if(Show.Holdings && t.Holder!=null)parts.Add("Holder · "+t.Holder);
            if(parts.Count>0) Add("place/"+t.Code,t.Name+" — "+string.Join("   /   ",parts),1);
        }
        return result;
    }

    static string? DiplomaticCaption(RealmChange change)
    {
        foreach(var suffix in new[]{" went from truce to war."," went from peace to war."," are no longer at war."})
            if(change.Text.EndsWith(suffix,StringComparison.Ordinal))
                return (change.Kind=="warBegan"?"War":"Peace")+" · "+change.Text[..^suffix.Length];
        return null;
    }

    // Use the observation itself when a whole name would not fit in the picture.
    static string Summary(Passage p) => p.Key.Split('/')[0] switch {
        "warBegan"=>"War broke out", "peaceEstablished"=>"A war ended",
        "truceBegan"=>"A truce began", "truceEnded" or "truceExpired"=>"A truce ended",
        "kingdomActive"=>"A kingdom became active", "kingdomInactive"=>"A kingdom fell inactive",
        "playerKingdomAppeared"=>"Our kingdom appears", "renamed"=>"A kingdom changed name",
        "marshalChanged"=>"Marshal changed", "leaderChanged"=>"Ruler changed",
        "playerFactionChanged" or "allegianceChanged"=>"Allegiance changed",
        "opening"=>"A quest in hand",
        "quest" when p.Text.StartsWith("We completed")=>"Quest completed",
        "quest" when p.Text.StartsWith("We failed")=>"Quest failed",
        "quest" when p.Text.StartsWith("We took up")=>"New quest",
        "quest"=>"Quest updated", "troop"=>"Recruits in the ranks",
        "party"=>"Company size changed", "fiefs"=>"Our holdings changed",
        "gold"=>"Treasury changed", "level"=>"Level changed",
        "territory"=>"Our kingdom’s lands", "morale"=>"Morale changed",
        "start"=>"Our first record", _=>"News of the realm"
    };

    public List<Leaf> Timeline(int count)
    {
        var choices=new List<(int Index,Passage Entry)>();
        var seen=new HashSet<string>();
        for(int i=0;i<Path.Length;i++) {
            var top=Events(i,false).Where(x=>x.Weight>=20 && (!seen.Contains(x.Key) || x.Key is "territory" or "level"))
                .OrderByDescending(x=>x.Weight).FirstOrDefault();
            if(top==null)continue;
            seen.Add(top.Key);
            choices.Add((i,top));
        }
        // Show a spread of dates, even if the same kingdom grew on consecutive records.
        var selected=choices.OrderByDescending(x=>x.Entry.Weight)
            .ThenByDescending(x=>x.Index).Take(count).OrderBy(x=>x.Index);
        return selected.Select(x=>new Leaf(x.Index,Start.CampaignDate==End.CampaignDate?Path[x.Index].Info.CampaignTime:
            Path.Count(p=>p.Info.CampaignDate==Path[x.Index].Info.CampaignDate)>1?Stamp(Path[x.Index].Info):Entry.Date(Path[x.Index].Info),
            x.Entry.Short??x.Entry.Text,Summary(x.Entry))).ToList();
    }
}
