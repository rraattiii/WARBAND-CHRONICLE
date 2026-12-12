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
        for(int i=0;i<5;i++) {
            string date=$"1258-05-{1+6*i:D2}";
            int level=4+i;
            Kingdom[] realms=[new(14,Kingdom.Supporters,"The Reed Coast",0xff396493,false,0,0,1),
                new(15,"east","Golden Vale",0xffb2643d,false,0,4,5)];
            var side=new DiplomaticSide(i is 1 or 2 ? -.4f : 0,i==3?7:0,0);
            var names=new[]{"Lady Ellin","Lord Calder","Sir Briar","Queen Cora","Lady Ruth","Lord Eden"};
            var nobles=names.Select((name,n)=>new Noble(n+1,"n"+n,name,"lord",n<3?14:15,realms[n/3].Name,n==3,
                2,170+n*26,0,6*i-4*n,3,6*i-4*n,false,null,null)).ToList();
            var realm=new RealmState(14,player,realms,[new(14,15,side,side,true)],
                nobles.Select(n=>new RealmMember(n.TroopId,n.Id,n.Name,n.FactionId!.Value,true)).ToArray());
            string[] towns=["Westmere","Highcross","Oldmill","Longwater","Briar","Eastwick","Harbour","Willow"];
            var sites=Enumerable.Range(0,32).Select(n=>{
                var k=realms[n%8<2+i?0:1];
                int owner=n==0 || (n==2 && i>=1) ? 0 : k.Id==14?1+n%2:4+n%3;
                string name=towns[n%8]+((n/8) switch {1=>" Castle",2=>" Ford",3=>" Fields",_=>""});
                return new Settlement("place"+n,name,n<8?"Town":n<16?"Castle":"Village",k.Id,k.Name,owner,
                    owner==0?"player":nobles[owner-1].Id,owner==0?player:names[owner-1],50,3,null,null,null,0,
                    null,null,null,-140+n%8*37+(n%3)*6,85-n/8*55+(n%5)*4,null,null,null);
            }).ToArray();
            var character=new CharacterStats(10+i,9,8,12,0,0,0,50+i*10,3,7,
                [new(1,"skl_leadership","Leadership","Charisma",2)],[80,65,70,62,55,60,30]);
            var state=new NativeState(date,"09:00",true,level,true,(uint)(410+i*311),0,
                850+i*630,45,45+i,54,.7f+i*.04f,
                [new(0,"player",player,1,0,false),new(7,"reed","Coastal Recruit",4+i*5,i%2,false){WeeklyWagePerTroop=2}],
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
    async void Explore()
    {
        var sandbox="example-"+Guid.NewGuid().ToString("N");
        try {
            await Task.Run(()=>Example.Create(sandbox));
            var demo=new JournalWindow(sandbox,example:true);
            await demo.ShowDialog(this);
        } catch(Exception e) {await Error(e);}
        finally {
            // This uniquely named database is exclusively owned by this read-only example.
            try { File.Delete(Path.Combine(Path.GetDirectoryName(new LocalFiles(sandbox).Home)!,"history-"+sandbox+".db")); }
            catch(Exception e){local.Log("Example cleanup",e);}
        }
    }

    async void DiscoverSaves()
    {
        try {
            var folder=options.Saves??(await Task.Run(WarbandFolders.Discover)).Saves;
            if(folder==null || !Directory.Exists(folder)){Import();return;}
            var files=Directory.EnumerateFiles(folder,"*.sav").Where(f=>LocalFiles.Slot(Path.GetFileName(f)) ||
                Path.GetFileName(f).Equals("last_savegame_backup.sav",StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(File.GetLastWriteTimeUtc).ToArray();
            if(files.Length==0){Import();return;}
            var selected=await Dialogs.Choose("Native saves",files,f=>
                (LocalFiles.Slot(Path.GetFileName(f))?Path.GetFileName(f):"Game backup · earlier save")+"    "+File.GetLastWriteTime(f).ToString("g")).ShowDialog<string?>(this);
            if(selected!=null)ImportFile(selected);
        } catch(Exception e){await Error(e);}
    }
}
