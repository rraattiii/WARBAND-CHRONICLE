using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using static WarbandChronicle.Ink;
using static WarbandChronicle.Dialogs;

namespace WarbandChronicle;

sealed partial class JournalWindow
{
    async void Export()
    {
        try {
            if(journal?.Entries.Length>0) {
                var pages=journal.Entries[..(index+1)];
                var folder=options.Module;
                if(!example && folder==null)folder=(await Task.Run(WarbandFolders.Discover)).Module;
                if(!closed)await new ExportWindow(profile,pages,example,folder).ShowDialog(this);
            }
        } catch(Exception e){await Error(e);}
    }
}

sealed partial class ExportWindow : Window
{
    readonly string? profile,terrain;
    readonly bool fiction;
    readonly Entry[] entries;
    int first,last;
    Format format;
    readonly Button[] tabs;
    readonly Button save,refresh;
    readonly Grid body;
    readonly StackPanel choices=new(){Spacing=6,Margin=new Thickness(0,0,14,0)};
    readonly StackPanel identity=new(){Spacing=6};
    readonly StackPanel privacy=new(){Spacing=3};
    readonly TextBlock start=Text("",18,Blue,true),end=Text("",18,Blue,true);
    readonly TextBlock status=Text("",17,Wine);
    readonly TextBlock caption=Text("",18,Wine,true);
    readonly TextBlock description=Text("",17);
    readonly ScrollViewer controls;
    readonly Border preview=new(){BorderBrush=Hairline,BorderThickness=new Thickness(1),Padding=new Thickness(7)};
    readonly TextBox alias=Field("Sharing alias"),title=Field("Custom title"),subtitle=Field("Subtitle");
    readonly CheckBox name,level,gold,army,realm,map,fiefs,standing,milestones,notes,campaign,stats,journal,detail;
    readonly Button edition,output,orientation,advanced;
    bool complete,plain,open;
    CancellationTokenSource? active;
    byte[]? prepared;
    Bitmap? image;
    readonly List<Bitmap> plates=[];
    bool closed,ready;
    static TextBox Field(string hint) {
        var box=new TextBox{PlaceholderText=hint,MaxLength=100,Classes={"parchment"},FontSize=18};
        Avalonia.Automation.AutomationProperties.SetName(box,hint);
        return box;
    }
    bool Book=>format==Format.Book;
    bool Pair=>format==Format.Comparison;
    string Extension=>Book?plain?"txt":"html":"png";
    CheckBox Option(StackPanel parent,string title,bool value)
    {
        var item=new CheckBox{Content=Text(title,17,Brown,true),IsChecked=value};
        Avalonia.Automation.AutomationProperties.SetName(item,title);
        item.IsCheckedChanged+=(_,_)=>Changed();
        parent.Children.Add(item);
        return item;
    }
    public ExportWindow(string? profile,Entry[] entries,bool fiction,string? module)
    {
        this.profile=profile;this.entries=entries;this.fiction=fiction;
        terrain=module==null || fiction?null:Path.Join(module,"map.txt");
        last=entries.Length-1;
        Title="Export your campaign";
        Width=1070;Height=724;MinWidth=680;MinHeight=365;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=Brush.Parse("#4e2216");FontFamily=Ink.Book;
        var page=Ink.Grid(rows:"Auto,Auto,*,Auto,Auto");
        page.Margin=new Thickness(20,12);
        Content=new Border {
            BorderBrush=Brush.Parse("#a47e47"),BorderThickness=new Thickness(4),Padding=new Thickness(3),
            Child=new Border {BorderBrush=Brush.Parse("#d3b37f"),BorderThickness=new Thickness(2),
                Background=new ImageBrush(BookArt.DialogPaper){Stretch=Stretch.Fill},Child=page}
        };
        var head=Text(fiction?"Export the fictional example":Title,30,Brown,true);
        head.HorizontalAlignment=HorizontalAlignment.Center;
        page.Place(head);
        var nav=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Spacing=8};
        tabs=[MetalKey("Campaign book",()=>Select(Format.Book),18),
            MetalKey("Campaign portrait",()=>Select(Format.Landscape),18),
            MetalKey("Map comparison",()=>Select(Format.Comparison),18)];
        foreach(var button in tabs){button.Width=188;nav.Children.Add(button);}
        tabs[2].IsEnabled=entries.Length>=2;
        if(!tabs[2].IsEnabled)ToolTip.SetTip(tabs[2],"Two saved records are needed.");
        page.Place(nav,row:1);
        body=Ink.Grid("315,14,*");
        body.Margin=new Thickness(0,9);
        page.Place(body,row:2);
        controls=Scroll(choices);
        body.Place(controls);
        var specimen=Ink.Grid(rows:"Auto,*");
        caption.TextAlignment=TextAlignment.Center;
        specimen.Place(caption);
        specimen.Place(preview,row:1);
        body.Place(specimen,2);

        choices.Children.Add(Caps("Selected records"));
        choices.Children.Add(Link(start,"First save",()=>PickEndpoint(true)));
        choices.Children.Add(Link(end,"Last save",()=>PickEndpoint(false)));
        choices.Children.Add(DoubleRule());
        Button Choice(string id,Action click) {
            var item=Link(Text("",18,Blue,true),id,click);
            choices.Children.Add(item);
            return item;
        }
        edition=Choice("Book edition",()=>{complete=!complete;Update();});
        output=Choice("Book format",()=>{plain=!plain;Update();});
        orientation=Choice("Picture layout",()=>{format=format==Format.Portrait?Format.Landscape:Format.Portrait;Update();});
        choices.Children.Add(description);
        choices.Children.Add(Guide.LinkTo(this,Topic.Sharing,"Editions and privacy  ›"));
        choices.Children.Add(identity);
        name=Option(identity,"Use character name",false);
        foreach(var field in new[]{alias,title,subtitle}) {
            field.TextChanged+=(_,_)=>Changed();
            identity.Children.Add(field);
        }
        alias.TextChanged+=(_,_)=>name.IsEnabled=string.IsNullOrWhiteSpace(alias.Text);
        identity.Children.Add(Text("An alias replaces your name. Leave both off for an anonymous heading.",16,Blue));
        choices.Children.Add(DoubleRule());
        advanced=Choice("Privacy options",()=>{
            open=!open;SetOptions();
            if(open)controls.ScrollToEnd();else controls.ScrollToHome();
        });
        choices.Children.Add(privacy);
        level=Option(privacy,"Level and experience",true);
        army=Option(privacy,"Company and morale",true);
        gold=Option(privacy,"Gold and wages",false);
        realm=Option(privacy,"Kingdoms and political colours",true);
        map=Option(privacy,"Atlas illustrations",true);
        fiefs=Option(privacy,"Personal fiefs and holders",false);
        standing=Option(privacy,"Renown and standing",true);
        milestones=Option(privacy,"Milestones and quests",true);
        journal=Option(privacy,"Chronological journal",true);
        detail=Option(privacy,"Political events and individual transfers",true);
        journal.IsCheckedChanged+=(_,_)=>SetOptions();
        stats=Option(privacy,"Personal records table",true);
        campaign=Option(privacy,"Journal campaign name",false);
        notes=Option(privacy,"Personal notes",false);
        privacy.Children.Add(Text("Review your own words before sharing. Captions and notes may contain private details.",16,Wine));
        status.TextAlignment=TextAlignment.Center;
        status.MaxLines=2;
        page.Place(status,row:3);
        var actions=new StackPanel { Orientation=Orientation.Horizontal,Spacing=12,HorizontalAlignment=HorizontalAlignment.Center };
        refresh=MetalKey("Preview",async ()=>await Prepare(),18);
        save=MetalKey("Save HTML",Save,18);
        actions.Children.Add(refresh);actions.Children.Add(save);actions.Children.Add(MetalKey("Cancel",Cancel,18));
        page.Place(actions,row:4);
        Update();
        ready=true;
        FitWindow(this,680,365);
        Opened+=async (_,_)=>{
            if(Screens.ScreenFromWindow(this) is {} screen) {
                Width=Math.Min(Width,screen.WorkingArea.Width/screen.Scaling-22);
                Height=Math.Min(Height,screen.WorkingArea.Height/screen.Scaling-52);
            }
            await Prepare();
        };
        KeyDown+=(_,e)=>{
            if(e.Key==Avalonia.Input.Key.Escape){Cancel();e.Handled=true;}
            else if(e.Key==Avalonia.Input.Key.F1){e.Handled=true;Guide.Open(this,Topic.Sharing);}
        };
        Closed+=(_,_)=>{closed=true;active?.Cancel();Clear();};
    }

    void Cancel(){if(active!=null)active.Cancel();else Close();}
    void Clear(){
        preview.Child=null;
        image?.Dispose();image=null;
        foreach(var plate in plates)plate.Dispose();
        plates.Clear();
        prepared=null;save.IsEnabled=false;
    }
    void Changed()
    {
        if(!ready || closed)return;
        Clear();
        preview.Child=Text("Choose Preview to see your changes.",19,Brown);
        status.Text="The previous preview has been cleared.";
    }
    void SetOptions(){
        ((TextBlock)advanced.Content!).Text=open?"‹ Back to title and dates":"Privacy and details   ▾";
        privacy.IsVisible=open;
        identity.IsVisible=!open;
        foreach(var control in new[]{level,army,gold,fiefs,standing,milestones,notes})control.IsVisible=!Pair;
        journal.IsVisible=stats.IsVisible=Book;
        detail.IsVisible=Book && journal.IsChecked==true;
        notes.IsEnabled=!Book || journal.IsChecked==true;
        campaign.IsVisible=!Pair;
        map.IsVisible=!Pair && (!Book || !plain);
        realm.IsVisible=!Pair;
        var noteLabel=Book?"Include personal notes":"Last personal note (excerpt)";
        notes.Content=Text(noteLabel,17,Brown,true);
        Avalonia.Automation.AutomationProperties.SetName(notes,noteLabel);
    }
    static void Rename(Button button,string value) {
        ((TextBlock)button.Content!).Text=value;
        Avalonia.Automation.AutomationProperties.SetName(button,value);
    }
    void Update() {
        for(int i=0;i<tabs.Length;i++)tabs[i].Classes.Set("selected",i==(Book?0:Pair?2:1));
        start.Text="From   "+Account.Stamp(entries[first].Info)+"  ▾";
        end.Text="Until    "+Account.Stamp(entries[last].Info)+"  ▾";
        edition.IsVisible=output.IsVisible=Book;orientation.IsVisible=!Book && !Pair;
        ((TextBlock)edition.Content!).Text=complete?"The Complete Record  ⇄":"The Chronicle  ⇄";
        ((TextBlock)output.Content!).Text=plain?"Plain text  ⇄":"Printable HTML  ⇄";
        ((TextBlock)orientation.Content!).Text=format==Format.Portrait?"Portrait · 1080 × 1350  ⇄":"Landscape · 1920 × 1080  ⇄";
        description.Text=Book?(complete?"Every selected record and enabled detail.":"A shorter account of significant changes.")+
            (plain?"":" Open the HTML offline to print or save as PDF."):
            Pair?"Two dated political maps. Choose an earlier and later record on this timeline.":
            "Change the layout above to switch between landscape and portrait.";
        caption.Text=Book?"Book preview   ·   "+(plain?"Plain text":"Reading view"):"Picture preview   ·   PNG";
        Rename(save,"Save "+Extension.ToUpperInvariant());
        SetOptions();
        Changed();
    }

    internal async void Select(Format kind) {
        if(active!=null)return;
        format=kind;
        if(Pair && first==last){first=0;last=entries.Length-1;}
        open=false;controls.ScrollToHome();
        Update();
        await Prepare();
    }
    async void PickEndpoint(bool beginning)
    {
        try {
            var range=beginning?entries.Take(last+(Pair?0:1)):entries.Skip(first+(Pair?1:0));
            var result=await Dialogs.Choose(beginning?"Begin with":"End with",range,e=>Account.Stamp(e.Info)+
                "    ·    Entry "+(Array.IndexOf(entries,e)+1)).ShowDialog<Entry?>(this);
            if(result==null)return;
            if(beginning)first=Array.IndexOf(entries,result);else last=Array.IndexOf(entries,result);
            Update();
        } catch(Exception e){Report(e);}
    }

    Sharing Options()=>new(name.IsChecked==true,alias.Text??"",title.Text??"",subtitle.Text??"",
        !Pair && level.IsChecked==true,!Pair && gold.IsChecked==true,!Pair && army.IsChecked==true,
        Pair || realm.IsChecked==true,Pair || map.IsChecked==true,!Pair && fiefs.IsChecked==true,
        !Pair && standing.IsChecked==true,!Pair && milestones.IsChecked==true,!Pair && notes.IsEnabled && notes.IsChecked==true,
        !Pair && campaign.IsChecked==true,stats.IsChecked==true,complete?Edition.Complete:Edition.Chronicle,
        !Book || journal.IsChecked==true,!Book || detail.IsChecked==true);

    void Report(Exception e,bool saving=false) {
        if(closed)return;
        if(e is OperationCanceledException){status.Text="Cancelled.";return;}
        new LocalFiles(profile).Log("Export",e);
        status.Text=saving
            ? $"Couldn’t save the {(Book?"book":"picture")}. Choose Save {Extension.ToUpperInvariant()} and try another local folder or filename."
            : e switch {
            InvalidOperationException when Pair=>"Choose two different records with political maps.",
            InvalidDataException=>"Check the selected campaign records and try a shorter range.",
            _=>"Unable to finish. Check free space and choose a new local file or a shorter range."
        };
    }
    void Busy(bool busy) {
        foreach(var b in tabs)b.IsEnabled=!busy;
        tabs[2].IsEnabled=!busy && entries.Length>=2;
        body.IsEnabled=refresh.IsEnabled=!busy;
        save.IsEnabled=!busy && prepared!=null;
        if(!busy){active?.Dispose();active=null;}
    }
    internal async Task Prepare()
    {
        if(active!=null || closed)return;
        Clear();Busy(true);
        status.Text="Preparing your preview…";
        active=new CancellationTokenSource();
        var token=active.Token;
        try {
            var choices=Options();
            var kind=format;
            bool html=!plain;
            var path=entries[first..(last+1)].Select(e=>e.Save).ToArray();
            var reading=new List<(string Tag,string Text)>();
            var bytes=await Task.Run(()=>{
                var account=Account.Load(profile,path,choices,fiction,token);
                using var art=new CampaignPrint(account,terrain,token);
                if(kind!=Format.Book)return art.Picture(kind);
                var book=CampaignBook.Compose(account,html,art,token,(tag,text)=>{
                    if(reading.Count<90)reading.Add((tag,text));
                });
                return System.Text.Encoding.UTF8.GetBytes(book);
            },token);
            token.ThrowIfCancellationRequested();
            if(Book)ShowBook(reading);
            else {
                using var stream=new MemoryStream(bytes);
                image=new Bitmap(stream);
                preview.Child=new Image{Source=image,Stretch=Stretch.Uniform};
            }
            prepared=bytes;
            status.Text=Book?"Preview of the opening pages. The file includes the full selected edition.":
                "Check the names and figures before saving. This picture stays on your computer.";
        } catch(Exception e){Report(e);}
        finally{Busy(false);}
    }

    void ShowBook(List<(string Tag,string Text)> rows){
        var panel=new StackPanel{Margin=new Thickness(18,14,24,14),Spacing=9};
        var shield=BookArt.Crest();
        shield.HorizontalAlignment=HorizontalAlignment.Center;
        panel.Children.Add(shield);
        foreach(var (tag,value) in rows) {
            if(tag=="map"){
                using var stream=new MemoryStream(Convert.FromBase64String(value));
                var bitmap=new Bitmap(stream);plates.Add(bitmap);
                panel.Children.Add(new Image{Source=bitmap,Stretch=Stretch.Uniform,MaxHeight=300});
                continue;
            }
            bool header=tag is "h1" or "h2" or "strong" or "h3";
            var line=Text(value,tag switch{"h1"=>34,"h2"=>26,_=>18},header?Wine:Brown,header);
            line.TextAlignment=tag is "p" or "blockquote" or "tr"?TextAlignment.Left:TextAlignment.Center;
            panel.Children.Add(line);
        }
        preview.Child=Scroll(panel);
    }

    async void Save() {
        if(active!=null || prepared is not {} bytes)return;
        active=new();var token=active.Token;
        Busy(true);
        try {
            string ext=Extension;
            var file=await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions{
                Title="Save to a new file",DefaultExtension=ext,SuggestedFileName="Chronicle-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"."+ext,
                FileTypeChoices=[new FilePickerFileType(ext.ToUpperInvariant()){Patterns=["*."+ext]}]});
            if(file?.TryGetLocalPath() is not string path){status.Text="Cancelled. No file was saved.";return;}
            if(!Path.GetExtension(path).Equals("."+ext,StringComparison.OrdinalIgnoreCase) || File.Exists(path) || !LocalFiles.Local(path)) {
                status.Text="Choose a new local filename ending in ."+ext;return;
            }
            await WriteNew(path,bytes,token);
            status.Text="Saved "+Path.GetFileName(path)+".";
        } catch(Exception e){Report(e,saving:true);}
        finally{Busy(false);}
    }
    internal static async Task WriteNew(string path,byte[] bytes,CancellationToken token){
        string part=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            await using(var output=new FileStream(part,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true))
                await output.WriteAsync(bytes,token);
            token.ThrowIfCancellationRequested();
            File.Move(part,path);
        } finally{File.Delete(part);}
    }
}
