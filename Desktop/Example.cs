using System.Security.Cryptography;
using Avalonia.Controls;
using static WarbandChronicle.Dialogs;

namespace WarbandChronicle;

// No installation, private history, module tables or original game artwork are used.
static class Example
{
    public const string Title = "Fictional example · The Reed Coast";
    public static void Create(string profile)
    {
        using var db = new HistoryStore(profile);
        long? parent=null;
        const string player="Marin of Westmere";
        int[] experience=[2590,3850,5240,7010,8720];
        for(int i=0;i<5;i++) {
            string date=$"1258-05-{1+6*i:D2}";
            int level=4+i;
            Kingdom[] realms=[new(14,Kingdom.Supporters,"The Reed Coast",0xff396493,false,0,0,1),
                new(15,"east","Golden Vale",0xffbd823f,false,0,4,5),
                new(16,"north","The Green March",0xff4e8350,false,0,7,8),
                new(17,"south","Crown of Ember",0xffaf4840,false,0,10,11)];
            var side=new DiplomaticSide(i is 1 or 2 ? -.4f : 0,i==3?7:0,0);
            // Only one pair has a recorded relationship. The matrix and the
            // conflict totals must count the same five unknown relationships.
            var unknown=new DiplomaticSide(null,null,null);
            var pairs=(from a in realms from b in realms where a.Id<b.Id
                let status=a.Id==14 && b.Id==15 ? side : unknown
                select new DiplomaticPair(a.Id,b.Id,status,status,true)).ToArray();
            var names=new[]{"Lady Ellin","Lord Calder","Sir Briar","Queen Cora","Lady Ruth","Lord Eden","Lady Linn","Lord Perrin","Sir Wynn","Lady Rowan","Sir Ferris","Lady Fay"};
            var nobles=names.Select((name,n)=>new Noble(n+1,"n"+n,name,"lord",14+n/3,realms[n/3].Name,n%3==0 && n>0,
                2,170+n*26,0,6*i-4*n,3,6*i-4*n,false,null,null)).ToList();
            var realm=new RealmState(14,player,realms,pairs,
                nobles.Select(n=>new RealmMember(n.TroopId,n.Id,n.Name,n.FactionId!.Value,true)).ToArray());
            string[] towns=["Westmere","Highcross","Oldmill","Longwater","Briar","Eastwick","Harbour","Willow"];
            string Place(int n)=>towns[n%8]+((n/8) switch {
                1=>" Castle",2=>" Ford",3=>" Fields",4=>" Hill",5=>" Hollow",6=>" End",7=>" Bridge",_=>""});
            var sites=Enumerable.Range(0,64).Select(n=>{
                int x=n%8,y=n/8;
                var k=realms[y<2 && x>1+i/2?2:y>5 && x<7-i/2?3:x<2+i?0:1];
                int owner=n==0 || (n==18 && i>=1) ? 0 : n==1 && i>=2 ? 1 : (k.Id-14)*3+1+n%3;
                string kind=y switch {0 or 6=>"Town",1 or 4=>"Castle",_=>"Village"};
                bool village=kind=="Village";
                int bound=x+8*(y==7?6:4);
                int guards=(village?10:kind=="Town"?120:65)+n%9+i*2;
                return new Settlement("place"+n,Place(n),kind,k.Id,k.Name,owner,
                    owner==0?"trp_player":nobles[owner-1].Id,owner==0?player:names[owner-1],42+n%23+i,3,
                    village?"Normal":"No siege",village?"place"+bound:null,village?Place(bound):null,0,
                    60+n+i*5,kind=="Town"?180+n*2:null,null,-127+x*35+(n*11%17),104-y*32+(n*7%17),guards,0,
                    [new("guard","Local Guard",guards,0,false)]);
            }).ToArray();
            var character=new CharacterStats(10+i,9,8,12,0,0,0,50+i*10,3,7,
                [new(1,"skl_leadership","Leadership","Charisma",2+i/2)],[80,65,70,62,55,60,30]);
            var state=new NativeState(date,"09:00",true,level,true,(uint)(410+i*311),0,
                experience[i],45,45+i,54,.7f+i*.04f,
                [new(0,"trp_player",player,1,0,false),new(13,"reed","Coastal Recruit",4+i*5,i%2,false){WeeklyWagePerTroop=2}],
                [new(0,"letters","Letters from Westmere",i<3?256:1536,1,i<3?[new(2,"Take the letters to Willow.")]:[])],
                character,nobles,realm,sites,new([new("bread","Bread",0,42-i,8),new("apples","Apples",0,16,4)],0));
            var save=new ParsedSave("Fictional",0,0,0,"Example",player,level,0,(ulong)(9+i*144)*100000,
                new(9,1,1,5,1258),"",state,0,0);
            parent=db.Import(Title,save,Convert.ToHexString(SHA256.HashData([(byte)i])),parent,false).SnapshotId;
        }
    }
}

sealed partial class JournalWindow
{
    bool openingExample;
    void Explore()=>Explore(false);
    internal async void Explore(bool tour)
    {
        if(example){if(tour)TourPage(0);return;}
        if(openingExample || closed)return;
        openingExample=true;
        var sandbox="example-"+Guid.NewGuid().ToString("N");
        try {
            await Task.Run(()=>Example.Create(sandbox));
            if(closed)return;
            var demo=new JournalWindow(sandbox,example:true);
            demo.beginTour=tour;
            demo.returnToCampaign=journal?.Campaigns.Count>0;
            await demo.ShowDialog(this);
            if(demo.findAfterTour && !closed)DiscoverSaves();
        } catch(Exception e) {if(!closed)await Error(e);}
        finally {
            openingExample=false;
            // This uniquely named database is exclusively owned by this read-only example.
            try { File.Delete(Path.Combine(Path.GetDirectoryName(new LocalFiles(sandbox).Home)!,"history-"+sandbox+".db")); }
            catch(Exception e){local.Log("Example cleanup",e);}
        }
    }

}
