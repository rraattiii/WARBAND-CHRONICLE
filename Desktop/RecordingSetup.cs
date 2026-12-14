using Avalonia.Controls;
using static WarbandChronicle.Ink;
using static WarbandChronicle.Dialogs;

namespace WarbandChronicle;

sealed partial class JournalWindow
{
    // Slot selection is a draft until both the player and Settings commit it.
    Window SetupRecording(Preferences draft)
    {
        var dialog=new Window();
        var body=new StackPanel{Spacing=8};
        var account=Text("",19,Wine,true);
        var explanation=Text("",18);
        var warning=Text("",17,Wine,true);
        var automaticGroup=new StackPanel();
        var automatic=Tick(automaticGroup,"Continue this campaign automatically",false);
        SlotLink? link=null;
        body.Children.Add(Text("Chronicle checks numbered saves in this folder while it’s running.",18));
        var folder=Text(draft.Saves??"Choose a save folder in Settings.",17,Blue);
        body.Children.Add(folder);
        body.Children.Add(DoubleRule());
        body.Children.Add(account);
        body.Children.Add(explanation);
        Button clear=null!;
        clear=Link(Text("Confirm every new save  ›",18,Blue,true),"Confirm every new save",()=>Reset());
        void Reset(){
            link=null;
            account.Text="Confirm every new save";
            explanation.Text="New saves wait for you in Recording and review. Choose the campaign and timeline there. You can leave Warband open.";
            automatic.IsChecked=false;
            automatic.IsVisible=clear.IsVisible=false;
            warning.Text="";
        }
        var pick=ActionButton("Choose a campaign and slot",async ()=>{
            try {
                var campaigns=journal?.Campaigns;
                if(campaigns==null || campaigns.Count==0){warning.Text="Open a campaign first, or start with confirmation.";return;}
                var target=campaigns.Count==1?campaigns[0]:await SelectCampaign(dialog,campaigns,profile);
                if(target==null)return;
                var selector=new DiscoveryWindow(draft,regularOnly:true);
                var selected=await selector.ShowDialog<SaveChoice?>(dialog);
                if(selected==null)return;
                Reset();
                if(!string.Equals(Path.GetDirectoryName(selected.File),Path.TrimEndingDirectorySeparator(draft.Saves!),StringComparison.OrdinalIgnoreCase)){
                    warning.Text="Choose a slot in the folder above or change the recording folder in Settings.";return;
                }
                using var db=new HistoryStore(profile);
                var rows=db.Snapshots(target.Campaign);
                var tips=CampaignHistory.Tips(rows).ToArray();
                if(tips.Length!=1 || tips[0].Sha256!=selected.Hash) {
                    warning.Text="This slot must match the latest save on a single timeline. Add the save first or keep confirmation on.";return;
                }
                var proposed=db.Associate(tips[0].Id,draft.Saves!,selected.Slot);
                if(db.RecordingTip(proposed.Campaign,proposed.Key)?.Id!=tips[0].Id){
                    warning.Text="Another campaign may match this save. Keep confirmation on.";return;
                }
                link=proposed;
                dialog.Height=625;
                account.Text=$"{target.Campaign}   ·   {selected.Player}   ·   {selected.Slot}";
                explanation.Text=selected.Summary;
                automatic.IsVisible=clear.IsVisible=true;
                warning.Text="Only turn this on if you keep playing from the latest save. A reload can go undetected and put a later save on the wrong timeline. Other slots always wait for review.";
            } catch(Exception e){Reset();local.Log("Choose slot",e);warning.Text="Couldn’t confirm this slot. You can still review each new save.";}
        });
        if(journal?.Campaigns.Count>0)body.Children.Add(pick);
        body.Children.Add(automaticGroup);body.Children.Add(warning);body.Children.Add(clear);
        body.Children.Add(Rule());
        body.Children.Add(Text(draft.Backups?"Backups requested for saves added to history. Waiting saves still need review.":"Backups are off. Recording alone cannot restore a game.",18,Brown,true));
        Reset();
        var go=Primary("Start recording",()=>dialog.Close(draft with {Recording=true,Follow=link,
            AutoContinue=link!=null && automatic.IsChecked==true}));
        Setup(dialog,"Set up recording",body,journal?.Campaigns.Count>0?490:405,Actions(go,ActionButton("Cancel",()=>dialog.Close())));
        return dialog;
    }

    Window CloseQuestion()
    {
        var ask=new Window();
        var panel=new StackPanel{Spacing=10};
        panel.Children.Add(Text("Keep recording in the background?",21,Wine,true));
        panel.Children.Add(Text("Use the crest beside the Windows clock to reopen Chronicle. Exiting stops recording until you open it again.",18));
        var remember=Tick(panel,"Remember my choice",false);
        void Choose(bool tray)=>ask.Close((tray,remember.IsChecked==true));
        var keep=Primary("Keep recording",()=>Choose(true));
        var quit=ActionButton("Exit Chronicle",()=>Choose(false));
        var cancel=ActionButton("Cancel",()=>ask.Close());
        cancel.Width=128;
        Setup(ask,"Close Chronicle",panel,360,Actions(keep,quit,cancel));
        return ask;
    }

    bool askingClose,hideOnce;
    async void AskOnClose()
    {
        if(askingClose)return;
        askingClose=true;
        try {
            var choice=await CloseQuestion().ShowDialog<(bool Tray,bool Remember)?>(this);
            if(choice==null)return;
            if(choice.Value.Remember) {
                var revised=options with{Tray=choice.Value.Tray,CloseChosen=true};
                LocalFiles.Write(local.Settings,revised);
                options=revised;
            }
            if(choice.Value.Tray){hideOnce=true;Close();}
            else await Finish();
        } catch(Exception e){await Error(e);}
        finally {askingClose=false;}
    }
}
