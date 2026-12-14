using Avalonia.Controls;
using static WarbandChronicle.Ink;
using static WarbandChronicle.Dialogs;

namespace WarbandChronicle;

sealed partial class JournalWindow
{
    async void Backups()
    {
        try {
            var shelf = new BackupShelf(local,options);
            var entries = await Task.Run(()=>shelf.List());
            if(closed)return;
            await BackupDialog(shelf,entries).ShowDialog(this);
        } catch(Exception e) {
            local.Log("List backups",e);
            await Unavailable("Folder").ShowDialog(this);
        }
    }

    Window BackupDialog(BackupShelf shelf,BackupEntry[] entries)
    {
        var d=new Window();
        var p=new StackPanel{Spacing=6};
        p.Children.Add(Text("Your history records what changed. A backup lets you recover a saved game.",19,Brown,true));
        if(local.HasBackupErrors)p.Children.Add(Text("A backup failed. Check the destination and retry in Recording and review, or import the original again.",18,Wine,true));
        if(options.Destination!=null && options.Destination!=local.DefaultBackups && !Directory.Exists(options.Destination))
            p.Children.Add(Text("Backup folder unavailable. Check the folder in Settings.",18,Wine,true));
        var available=entries.Where(e=>e.Record!=null && e.Status is "Verified" or "Unchecked").ToArray();
        p.Children.Add(Text($"{JournalText.Count(available.Length,"backup")} available   ·   {available.Sum(x=>x.Record!.Size)/1048576d:N1} MiB   ·   Backups {(options.Backups?"on":"off")}",19,Wine,true));
        if(entries.Length==0)p.Children.Add(Text(options.Backups?"No copies here yet. Add a save to make a backup.":"Choose Back up my saves in Settings to keep recovery copies.",18));
        Button? single=null;
        foreach(var item in entries){
            string caption=item.Record is {} r?$"{r.Player}   ·   {JournalText.Date(r.Day)} at {r.Time}":"Unreadable backup";
            p.Children.Add(DoubleRule());
            p.Children.Add(Text(caption+(item.Managed && item.Protected?"   ·   Kept during cleanup":""),19,Wine,true));
            if(item.Record is {} record)p.Children.Add(Text($"{record.Campaign}   ·   {SlotLabel(record.Slot)}   ·   {record.Size/1048576d:N1} MiB\nCreated {record.CapturedUtc.ToLocalTime():g}",17));
            string note=item.Status switch {
                "Missing"=>"Backup unavailable. Check the folder.",
                "Damaged"=>"This backup is damaged.",
                "Unreadable" or "Receipt mismatch"=>"Couldn’t confirm the backup details.",
                _ when item.Managed=>"Checked at creation. Verify before recovery.",
                _=>"Verify this copy before using it."
            };
            p.Children.Add(Text(note,17));
            var button=ActionButton("Verify backup",()=>{d.Close();ReviewCopy(shelf,item);});
            Avalonia.Automation.AutomationProperties.SetName(button,"Verify backup · "+caption);
            if(entries.Length==1)single=button;else p.Children.Add(button);
        }
        p.Children.Add(DoubleRule());
        p.Children.Add(Text((options.Keep==0?"Keep all copies":$"Keep the latest {options.Keep} per campaign"),18,Brown,true));
        p.Children.Add(Text(shelf.Folder==Path.Join(local.DefaultBackups,"Chronicle-Recovery")
            ?"Local app data   ›   Warband Chronicle   ›   Backups   ›   Chronicle-Recovery":shelf.Folder,17));
        if(Directory.Exists(shelf.Folder))p.Children.Add(Link(Text("Open folder  ›",18,Blue,true),"Open folder",async ()=>{
            try{OpenDirectory(shelf.Folder);}catch{await Message(d,"Folder unavailable","Check the backup directory in Advanced settings.");}
        }));
        var bottom=new StackPanel{Spacing=6};
        bottom.Children.Add(Guide.LinkTo(d,Topic.Backups,"How to recover a saved game  ›"));
        var keys=Actions();
        if(single!=null){single.Width=166;single.Classes.Add("selected");keys.Children.Add(single);}
        var settings=ActionButton("Backup settings",()=>{d.Close();Settings();});settings.Width=182;keys.Children.Add(settings);
        var close=ActionButton("Close",()=>d.Close());close.Width=127;keys.Children.Add(close);
        bottom.Children.Add(keys);
        Setup(d,"Your backups",p,entries.Length==0?480:entries.Length==1?605:656,bottom);
        return d;
    }

    static string SlotLabel(string slot) =>
        slot.Length==73 && LocalFiles.Slot(slot[..4]+".sav") ? slot[..4]+".sav" : slot;

    Window Unavailable(string reason)
    {
        var d=new Window();
        var body=new StackPanel{Spacing=10};
        body.Children.Add(Text(reason switch {
            "Missing"=>"The saved game is missing from this backup.",
            "Folder"=>"Chronicle couldn’t open the backup folder.",
            "Damaged"=>"This backup is damaged. Try another copy.",
            _=>"Couldn’t confirm the backup details. Keep the files and try another copy."
        },19,Wine,true));
        body.Children.Add(Text("Your campaign history is unchanged. Check the backup folder in Advanced settings.",18));
        Setup(d,"Backup unavailable",body,335,Actions(ActionButton("Backup settings",()=>{d.Close();Settings();}),ActionButton("Close",()=>d.Close())));
        return d;
    }

    static Window Verified(BackupEntry check,DateTime verified)
    {
        var d=new Window();
        var p=new StackPanel{Spacing=9};
        var r=check.Record!;
        p.Children.Add(Text($"{r.Player}   ·   {JournalText.Date(r.Day)} at {r.Time}",21,Wine,true));
        p.Children.Add(Text($"{r.Campaign}   ·   {SlotLabel(r.Slot)}   ·   {r.Size/1048576d:N1} MiB\nCreated {r.CapturedUtc.ToLocalTime():g}   ·   Checked {verified:g}",18));
        p.Children.Add(Text("Choose a separate folder outside Warband and its saves. Chronicle checks the copy again when you export.",18));
        p.Children.Add(Primary("Export a copy",()=>d.Close("export")));
        var digest=Text("SHA-256   "+r.Hash,16);
        digest.IsVisible=false;
        p.Children.Add(Link(Text("Checksum details  ›",17,Blue,true),"Checksum details",()=>digest.IsVisible=!digest.IsVisible));
        p.Children.Add(digest);
        if(check.Managed){
            p.Children.Add(ActionButton(check.Protected?"Allow cleanup":"Keep during cleanup",()=>d.Close("protect")));
            if(!check.Protected){
                p.Children.Add(DoubleRule());
                var remove=Link(Text("Remove backup",17,Wine,true),"Remove backup",()=>d.Close("remove"));
                remove.Classes.Add("danger");
                p.Children.Add(remove);
            }
        }
        Setup(d,"Backup verified",p,check.Managed && !check.Protected?592:522,ActionButton("Close",()=>d.Close()));
        return d;
    }

    static Window RecoveryReceipt(string path, string? saves=null, BackupRecord? record=null)
    {
        var d=new Window();
        var p=new StackPanel{Spacing=8};
        if(record!=null)
            p.Children.Add(Text($"{record.Player}   ·   {JournalText.Date(record.Day)} at {record.Time}",20,Wine,true));
        p.Children.Add(Text("This copy matches your verified backup. To protect newer saves, Chronicle leaves your game slots untouched.",18));
        p.Children.Add(new SelectableTextBlock {Text=path,FontFamily=Book,FontSize=17,Foreground=Blue,TextWrapping=Avalonia.Media.TextWrapping.Wrap});
        p.Children.Add(DoubleRule());
        p.Children.Add(Text("How to use the copy",20,Brown,true));
        p.Children.Add(Text("1. Check for a free slot in Warband, then close the game.",18));
        p.Children.Add(Text("2. Open Documents → Mount&Blade Warband Savegames → Native, or the folder where you keep your numbered saves.",18));
        var folder=saves??Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Mount&Blade Warband Savegames","Native");
        if(LocalFiles.Local(folder) && Directory.Exists(folder)){
            string caption=saves==null?"Open Native save folder":"Open selected save folder";
            p.Children.Add(Link(Text(caption+"  ›",18,Blue,true),caption,async ()=>{
                try{OpenDirectory(folder);}catch{await Message(d,"Folder unavailable","Check the save folder in Advanced settings.");}
            }));
        }
        p.Children.Add(Text("3. Show file extensions in Explorer. Rename a second copy to an unused slot name. Use sg08.sav only if that file is absent and the slot is free. Copy it into Native.",18));
        p.Children.Add(Text("Reopen Warband and check the character and date before playing.",18));
        var bottom=new StackPanel{Spacing=6};
        bottom.Children.Add(Text("Stop if all slots are full or you’re unsure. Never replace a file.",18,Wine,true));
        bottom.Children.Add(Actions(Primary("Show in folder",async ()=>{
            try{OpenDirectory(Path.GetDirectoryName(path)!);}catch{await Message(d,"Folder unavailable","Use the destination shown above.");}
        }),ActionButton("Done",()=>d.Close())));
        Setup(d,"Recovered save exported",p,668,bottom);
        return d;
    }

    async void ReviewCopy(BackupShelf shelf,BackupEntry item)
    {
        try {
            var check=await Task.Run(()=>shelf.Verify(item));
            if(closed)return;
            if(check.Record==null || check.Status!="Verified"){
                await Unavailable(check.Status).ShowDialog(this);return;
            }
            var action=await Verified(check,DateTime.Now).ShowDialog<string?>(this);
            if(action=="export" && await Pick(this,"Choose a separate recovery folder") is {} folder) {
                string file=await Task.Run(()=>shelf.Export(check,folder));
                await RecoveryReceipt(file,options.Saves,check.Record).ShowDialog(this);
            }else if(action=="remove" && await Confirm(this,"Permanently remove this recovery copy?","Remove only this backup"))
                await Task.Run(()=>shelf.Remove(check));
            else if(action=="protect") {
                await Task.Run(()=>shelf.Protect(check,!check.Protected));
                Backups();
            }
        } catch(Exception e){local.Log("Recovery",e);await Message(this,"Couldn’t finish recovery","Verify the backup again and choose another folder outside Warband. Existing saves have been kept.");}
    }
}
