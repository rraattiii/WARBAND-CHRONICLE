using Avalonia.Controls;
using Avalonia.Layout;
using static WarbandChronicle.Ink;
using static WarbandChronicle.Dialogs;

namespace WarbandChronicle;

sealed class ImportWindow : Window
{
    readonly string? profile;
    readonly Journal journal;
    readonly SaveChoice choice;
    readonly StackPanel fields=new(){Spacing=8}, destination=new(){Spacing=7},actions;
    readonly Control description;
    readonly TextBox label=new(){PlaceholderText="Campaign name",MaxLength=180,TextWrapping=Avalonia.Media.TextWrapping.Wrap,Classes={"parchment"}};
    readonly TextBlock status=Text("",17,Wine,true);
    readonly Button save;
    List<SnapshotInfo> rows=[];
    string? target;
    SnapshotInfo? parent;
    bool busy,newCampaign,separate,reprocess,advanced;

    public ImportWindow(string? profile,Journal journal,SaveChoice choice)
    {
        this.profile=profile;this.journal=journal;this.choice=choice;
        description=choice.Description(false);
        fields.Children.Add(description);
        fields.Children.Add(DoubleRule());
        fields.Children.Add(destination);
        save=Primary("Open this campaign",Submit);
        actions=Actions(save,ActionButton("Cancel",()=>Close()),Guide.LinkTo(this,Topic.Reading,"About timelines"));
        var bottom=new StackPanel{Spacing=5};
        bottom.Children.Add(status);
        bottom.Children.Add(actions);
        Setup(this,"Add this save",fields,594,bottom);
        MinWidth=420;
        ScrollViewer.SetHorizontalScrollBarVisibility(label,Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled);
        Avalonia.Automation.AutomationProperties.SetName(label,"Campaign name");
        label.Text=choice.Player;
        if(journal.Campaigns.Count==0)NewCampaign();
        else Destinations();
        Closing+=(_,e)=>e.Cancel=busy;
    }

    Button Action(string title,Action click)
    {
        var b=Link(Text(title,19,Blue,true),title,click);
        b.Classes.Add("choice");b.Padding=new Avalonia.Thickness(3);
        b.HorizontalAlignment=HorizontalAlignment.Stretch;
        destination.Children.Add(b);
        return b;
    }
    void Write(string line)=>destination.Children.Add(Text(line,18));
    void Reset()
    {
        description.IsVisible=true;
        destination.Children.Clear();
        save.IsEnabled=false;
        status.Text="";
        if(fields.Parent is ScrollViewer scroller)scroller.ScrollToHome();
    }
    void Destinations()
    {
        Reset();target=null;parent=null;newCampaign=separate=reprocess=advanced=false;
        Height=444;save.IsVisible=false;
        description.IsVisible=false;
        destination.Children.Add(Text($"{choice.Player}   ·   {choice.When}",20,Wine,true));
        // Both choices stay together above the explanation on compact displays.
        destination.Children.Add(Primary("Continue an existing campaign",async ()=>{
            try{
                var item=journal.Campaigns.Count==1?journal.Campaigns[0]:await SelectCampaign(this,journal.Campaigns,profile);
                if(item==null)return;
                using var store=new HistoryStore(profile);
                var records=store.Snapshots(item.Campaign);
                Choose(item.Campaign,records);
            }catch(Exception e){status.Text=PlayerMessages.History(e);}
        }));
        destination.Children.Add(ActionButton("Track as a separate campaign",NewCampaign));
        Write("Two characters with the same name can have different campaigns.");
    }
    void Back(){if(journal.Campaigns.Count>0)Action("‹ Change campaign",Destinations);}
    void NewCampaign()
    {
        Height=journal.Campaigns.Count==0?450:492;save.IsVisible=true;
        Reset();newCampaign=true;parent=null;separate=reprocess=false;
        Write("Campaign name   ·   Change it if you like.");
        destination.Children.Add(label);
        Write("Your history stays here. Your Warband save stays untouched.");
        Back();
        save.IsEnabled=true;
    }
    internal void Choose(string campaign,List<SnapshotInfo> records)
    {
        target=campaign;rows=records;newCampaign=advanced=reprocess=separate=false;parent=null;
        Details();
    }
    void Details()
    {
        Reset();
        Height=advanced?645:492;save.IsVisible=true;
        var latest=rows.MaxBy(s=>s.GameTicks);
        var duplicate=rows.FirstOrDefault(s=>s.Sha256==choice.Hash);
        var earlier=rows.Where(s=>(ulong)s.GameTicks<=choice.Ticks).ToList();
        string Stamp(SnapshotInfo s)=>Entry.Date(s)+" at "+s.CampaignTime;
        bool older=latest!=null && choice.Ticks<(ulong)latest.GameTicks;
        description.IsVisible=false;
        destination.Children.Add(Text($"{target}   ·   {choice.Player}",20,Wine,true));
        if(!older || duplicate!=null)Write("Selected save   ·   "+choice.When);
        if(duplicate!=null){
            Write("This save is already in this campaign. You can check it again without adding a second entry.");
            save.IsEnabled=true;
        }else if(latest!=null){
            if(older)Write($"Earlier save   ·   {choice.When}\nLatest entry   ·   {Stamp(latest)}");
            if(parent!=null) {
                Write("Continue from "+Stamp(parent)+". The other entries will be kept.");
                save.IsEnabled=true;
            }else if(separate){
                Write("This timeline starts here. All earlier and later saves stay in their original timelines.");
                save.IsEnabled=true;
            }else if(!older)Write("Which save did you play from? Keep a separate timeline if you’re unsure.");
            if(older && !separate && parent==null){
                destination.Children.Add(Primary("Keep a separate timeline",Separate));
                Write(earlier.Count==0
                    ?"This save comes before every entry. A separate timeline keeps your current history intact."
                    :"This save is from earlier in the campaign. You can keep both timelines or choose the save you played from.");
            }
            if(earlier.Count>0) {
                var tips=CampaignHistory.Tips(rows).ToArray();
                if(parent==null && !older && tips.Length==1)
                    Action("Continue from "+Stamp(tips[0]),()=>{parent=tips[0];separate=false;Details();});
                if(earlier.Count>1 || older || parent!=null || tips.Length>1)
                    Action("Choose where this save belongs  ›",async ()=>{
                        var selected=await SelectParent(this,earlier);
                        if(selected!=null){parent=selected;separate=false;Details();}
                    });
            }
            if(!separate && (!older || parent!=null))destination.Children.Add(ActionButton("Keep a separate timeline",Separate));
            void Separate(){separate=true;parent=null;Details();}
        }else{Write("This will be the first record in this journal.");save.IsEnabled=true;}
        save.IsVisible=save.IsEnabled;
        if(duplicate==null){Back();return;}
        Action(advanced?"Hide advanced options":"Advanced options  ▾",()=>{advanced=!advanced;reprocess=false;Details();});
        if(advanced){
            var restore=new CheckBox{Content=Text("Restore missing campaign details",17,Brown,true),IsChecked=reprocess};
            restore.IsCheckedChanged+=(_,_)=>{
                reprocess=restore.IsChecked==true;
                save.IsEnabled=reprocess || duplicate!=null || parent!=null || separate;
            };
            destination.Children.Add(restore);
            Write("Requires the matching original save. Only missing details will be filled.");
        }
        Back();
    }

    async void Submit()
    {
        if(busy || !save.IsEnabled)return;
        string path=choice.File,native=choice.Module;
        string campaign=newCampaign?label.Text?.Trim()??"":target!;
        if(string.IsNullOrWhiteSpace(campaign)){status.Text="Give this campaign a name.";return;}
        long? parentId=reprocess?null:parent?.Id;
        busy = true;
        fields.IsEnabled = actions.IsEnabled = false;
        status.Text = "Reading save…";
        try {
            var local = new LocalFiles(profile);
            var prefs = local.Load(out _);
            bool backupFailed = false;
            var result = await Task.Run(async () => {
                using var captured = await Capture.Take(local,path,native,CancellationToken.None);
                if(captured.Hash!=choice.Hash)throw new IOException("Save changed during capture.");
                local.CheckPending(path,captured.Hash);
                using var db = new HistoryStore(profile);
                var added = db.Import(campaign,captured.Save,captured.Hash,parentId,separate,newCampaign,reprocess);
                if (prefs.Backups) {
                    try {
                        new BackupShelf(local,prefs).CheckFolder(new BackupShelf(local,prefs).Folder,Path.GetDirectoryName(path));
                        var info = db.Get(added.SnapshotId).Info;
                        BackupShelf.Archive(local,prefs,captured,info,db.Campaigns().Single(c => c.Campaign == campaign).Id,
                            local.OriginalSlot(path),CampaignHistory.Lineage(db.Snapshots(campaign),info.Id)[0]);
                    } catch (Exception e) { backupFailed = true; local.Log("Backup",e); }
                    local.BackupOutcome(captured.Hash,backupFailed);
                }
                if (!backupFailed && local.Pending().Contains(path) && LocalFiles.Hash(path) == captured.Hash &&
                    Path.GetFileNameWithoutExtension(path)[5..] == captured.Hash) File.Delete(path);
                return added;
            });
            if (backupFailed) await Dialogs.Message(this,"Backup unavailable",
                "Your history is recorded. The recovery copy could not be verified. Check the backup folder and import this save again.");
            busy = false;
            Close(result);
        } catch (Exception e) {
            new LocalFiles(profile).Log("Import",e);
            status.Text = PlayerMessages.Import(e);
        } finally {
            busy = false;
            fields.IsEnabled = actions.IsEnabled = true;
        }
    }
}
