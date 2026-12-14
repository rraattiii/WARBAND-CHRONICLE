using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using static WarbandChronicle.Ink;
using static WarbandChronicle.Dialogs;

namespace WarbandChronicle;

enum Topic { Contents, Start, Finding, Recording, Reading, Character, Supplies, Treasury, Kingdoms,
    Council, Atlas, Quests, Backups, Sharing, Questions, Trouble }

// The guide has no profile, journal or recorder. Its plates come only from the fictional example.
sealed class Guide : Window
{
    sealed record Page(string Name,string Route,string Picture,string Lead,string Detail);
    static readonly Page[] Chapters=[
        new("How Warband Chronicle works","","","",""),
        new("Getting started","Find my saves","Saves",
            "Chronicle reads Warband Native 1.174 saves. Each different save you add becomes a page in your journal. Your originals stay untouched.",
            "Choose Find my saves, select your character and choose Open this campaign. You can change the journal name first. No game installed? Choose Explore an example campaign on the welcome page."),
        new("Finding your saves","Find my saves","Saves",
            "Look for your character, the date in Calradia and your party size. File written is the Windows timestamp. The most recently written file can show an earlier campaign date.",
            "Choose Can’t find your save? to browse manually. Look in Documents, then Mount&Blade Warband Savegames, then Native. The game files are in a different place. Choose Modules, then Native, inside the Warband installation you play."),
        new("Recording and closing","Menu   ›   Settings","Recording",
            "Choose Automatically record saves, then Set up recording. Check the folder before you start. Review each new save unless you’ve asked Chronicle to continue a particular slot.",
            "A later date can hide a reload. Keep confirmation on if you play several timelines. When closing, choose to keep recording beside the Windows clock or exit to stop. Backups are a separate choice."),
        new("Campaigns and timelines","Chronicle   ›   Earlier save","Chronicle",
            "Choose a date or use Earlier save and Later save. Choose your character’s name to switch campaigns. Even characters with the same name can have separate journals.",
            "When adding a save, choose the entry you played from. If you’re unsure, choose Keep a separate timeline. This preserves both versions in the same journal. Use Choose timeline above the dates to return to a different ending."),
        new("Character and army","Character   /   Army","Character",
            "Follow level, skills and experience under Character. Choose Army to see your soldiers, prisoners and weekly wages.",
            "Compare two recorded moments with the save arrows. A smaller company tells you the numbers changed. It can’t tell you who was dismissed, captured or lost in battle."),
        new("Morale and provisions","Army   ›   Provisions","Provisions",
            "Morale is the company’s saved score rounded to the nearest point. The Morale page shows how it changed. Food variety and leadership offer clues, but a save can’t tell you every cause.",
            "Provisions estimates how long the food you carried might last at that party size. New recruits, fresh supplies or a change in what you carry can alter the estimate."),
        new("Treasury","Treasury","Treasury",
            "See how many denars you had at each save. A change in your balance is the difference between two recorded totals.",
            "Use the earlier and later saves to follow a rise or fall. A large increase doesn’t tell Chronicle whether you sold goods, collected rents or earned a reward."),
        new("Kingdoms and nobles","Realm   ›   Kingdoms","Realm",
            "Under Realm, choose a kingdom to see its lands. Open Diplomacy for wars and peace, or Nobility to find a lord by name.",
            "A kingdom may control many towns, castles and villages while you personally hold only a few. Use Settlements to see who holds each place."),
        new("Royal Council","Realm   ›   Council","Realm",
            "Choose a kingdom to see its vassals and the land they hold. A positive relation means the lord favours you. A negative number means the lord dislikes you.",
            "Compare two lords or look at Changes. A missing value means there isn’t enough information. Personal holdings count only land held directly by your character."),
        new("Atlas of Calradia","Realm   ›   Atlas","Atlas",
            "Choose a mark on the timeline or use Play. At the last save, choose Replay. Drag to move around the map and choose Find to look up a settlement.",
            "Warband records who controls each place. Chronicle estimates the borders between them. Changes only skips saves without matching changes. Press Escape to close search or return to the book."),
        new("Quests","Quests","Quests",
            "Open the quest journal at the date you want to read. A new quest or a completed task can appear in your Chronicle too.",
            "Earlier objectives can disappear when a quest ends. If the saves don’t show an outcome, Chronicle can’t say whether you succeeded, failed or cancelled it."),
        new("Backups and recovery","Menu   ›   Backups","Backups",
            "A journal entry can’t restore your game. Turn on Back up my saves in Settings to keep separate copies of saves as you add them.",
            "Choose Verify backup, then Export a copy to a separate folder. Close Warband before copying it into an unused numbered slot. Never replace a save you need. Choose Keep during cleanup to save a favourite when removing older copies."),
        new("Export and privacy","Menu   ›   Export","Chronicle",
            "The Chronicle tells a shorter story. The Complete Record keeps each selected entry and the details you enable. Open the HTML book in a browser to print it or save a PDF.",
            "For a picture choose Campaign portrait. Use Privacy and details to check your name, gold, holdings and notes. An alias replaces your character name. Read your own text before sharing. Choose Preview after changes, then Save."),
        new("Common questions","Menu   ›   Exit Chronicle","Recording",
            "Do I need to leave it open? Only for automatic recording. You can add saves yourself whenever you like. No account or internet connection is needed.",
            "Can I see my whole campaign? Only if you still have the saves. An overwritten save may leave a gap. Check Warband’s automatic backup or copies you kept earlier."),
        new("Versions and help","Menu   ›   Recording and review","Recording",
            "Chronicle supports Warband Native 1.174. Other modules and versions may store information differently. If no saves appear, finish saving in Warband and choose your Native save folder.",
            "If recording stops, check the save folder and game files in Advanced settings. Check the recording status for waiting saves. For an incomplete file, try another save or verify a backup.")
    ];
    readonly Grid body=Ink.Grid(), foot=Ink.Grid("Auto,*,Auto");
    readonly TextBlock title=Heading("How it works",33), count=Text("",17,Wine,true);
    readonly StackPanel right=new(){Orientation=Orientation.Horizontal,Spacing=8};
    readonly Dictionary<string,Bitmap> plates=new();
    bool tourRequested;
    int chapter;
    const int Index=-1;
    internal int Chapter=>chapter;
    public static async void Open(Window owner,Topic topic=Topic.Contents)
    {
        var guide=new Guide(topic,owner is JournalWindow);
        await guide.ShowDialog(owner);
        if(guide.tourRequested && owner is JournalWindow window)window.Explore(true);
    }
    public static Button LinkTo(Window owner,Topic topic,string caption)=>
        Link(Text(caption,18,Blue,true),caption,()=>Open(owner,topic));

    readonly bool canTour;
    public Guide(Topic topic=Topic.Contents,bool canTour=true)
    {
        this.canTour=canTour;
        Title="How it works";
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Width=974;Height=632;MinWidth=660;MinHeight=365;
        FontFamily=Ink.Book;
        Background=Brush.Parse("#492819");
        var frame=Ink.Grid(rows:"Auto,*,Auto");
        frame.Margin=new Thickness(25,14);
        Content=new Border{
            BorderBrush=Brush.Parse("#b38440"),BorderThickness=new Thickness(4),Padding=new Thickness(3),
            Child=new Border{BorderBrush=Brush.Parse("#dfbd79"),BorderThickness=new Thickness(2),
                Background=new ImageBrush(BookArt.DialogPaper){Stretch=Stretch.Fill},Child=frame}};
        var head=Ink.Grid("Auto,*,Auto");
        var crest=BookArt.Crest();crest.Height=42;crest.Width=36;crest.Margin=new Thickness(0,0,14,0);
        head.Place(crest);head.Place(title,1);
        head.Place(Link(Text("Return to Chronicle  ›",18,Blue,true),"Return to Chronicle",()=>Close()),2);
        frame.Place(head);
        body.Margin=new Thickness(0,8,0,12);
        frame.Place(body,row:1);frame.Place(foot,row:2);
        foot.Place(count,1);count.HorizontalAlignment=HorizontalAlignment.Center;
        foot.Place(right,2);
        FitWindow(this,660,365);
        ShowPage((int)topic);
        Opened+=(_,_)=>{
            if(Screens.ScreenFromWindow(this) is {} screen) {
                Width=Math.Min(Width,screen.WorkingArea.Width/screen.Scaling-24);
                Height=Math.Min(Height,screen.WorkingArea.Height/screen.Scaling-52);
            }
        };
        KeyDown+=(_,e)=>{
            if(e.Key!=Key.Escape || e.Handled)return;
            e.Handled=true;
            Close();
        };
        Closed+=(_,_)=>{foreach(var picture in plates.Values)picture.Dispose();plates.Clear();};
    }
    Bitmap Picture(string name)
    {
        if(plates.TryGetValue(name,out var plate))return plate;
        using var stream=Avalonia.Platform.AssetLoader.Open(new Uri("avares://WarbandChronicle/Assets/Guide/"+name+".jpg"));
        return plates[name]=new Bitmap(stream);
    }

    static Control Woodcut(int index)
    {
        var motifs=new[]{
            "M5,15 Q25,10 43,19 Q62,10 82,15 L82,55 Q60,50 43,60 Q24,50 5,55 Z M43,19 V60 M11,22 Q24,19 37,26 M11,30 Q24,27 37,34 M11,38 Q24,35 37,42 M49,26 Q63,19 76,22 M49,34 Q63,27 76,30 M49,42 Q63,35 76,38",
            "M23,9 H70 Q79,9 77,20 H66 M68,10 V41 M21,9 Q15,10 15,20 V52 M15,52 Q14,59 23,59 H54 Q47,54 50,48 H16 M26,20 H58 M26,28 H58 M26,36 H45 M56,49 L54,64 L62,59 L68,64 L70,49 M54,44 A9,9 0 1 0 72,44 A9,9 0 1 0 54,44",
            "M5,50 H83 M12,50 V25 H28 L22,31 L28,37 H12 M41,50 V16 H57 L51,22 L57,28 H41 M70,50 V7 H86 L80,13 L86,19 H70 M7,56 H19 M35,56 H47 M64,56 H76"
        };
        return new Avalonia.Controls.Shapes.Path{Data=Geometry.Parse(motifs[index]),Stroke=Wine,
            StrokeThickness=2.4,Stretch=Stretch.Uniform,Margin=new Thickness(14,9),Fill=Brush.Parse("#30AD6A23")};
    }
    Control Overview()
    {
        var panel=new StackPanel{Spacing=9};
        var rows=new[] {
            ("Play Warband","Save your campaign in Warband as usual.","Chronicle"),
            ("Open your save","Choose Find my saves. Select a save and open the campaign to start your history.","Saves"),
            ("Keep playing","Add another save to see what changed, or set up automatic recording while Chronicle is running.","Character"),
            ("Explore your history","Revisit a date, compare your company or play through changes on the political map.","Coast")
        };
        for(int i=0;i<rows.Length;i++){
            var (name,detail,picture)=rows[i];
            var row=Ink.Grid("128,18,*");
            row.Place(new Border{BorderBrush=Wine,BorderThickness=new Thickness(1),Height=78,
                ClipToBounds=true,Child=i<3?Woodcut(i):new Image{Source=Picture(picture),Stretch=Stretch.UniformToFill}});
            var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            words.Children.Add(Text($"0{i+1}   {name}",22,Wine,true));
            words.Children.Add(Text(detail,19));
            row.Place(words,2);
            panel.Children.Add(row);panel.Children.Add(Rule());
        }
        panel.Children.Add(Text("Chronicle can only show the history in the saves you provide.",18,Blue,true));
        return panel;
    }

    async void Enlarge(string title,Bitmap picture) => await Illustration(title,picture).ShowDialog(this);

    internal static Window Illustration(string title,Bitmap picture)
    {
        var dialog=new Window();
        Setup(dialog,title,new Image{Source=picture,MaxHeight=570,Stretch=Stretch.Uniform},690,
            ActionButton("Back to guide",()=>dialog.Close()));
        dialog.Width=960;
        return dialog;
    }

    internal void ShowPage(int number)
    {
        chapter=number;
        var item=Chapters[Math.Max(0,number)];
        title.Text=number==Index?"Guide contents":item.Name;
        body.Children.Clear();right.Children.Clear();
        foreach(var b in foot.Children.OfType<Button>().ToArray())foot.Children.Remove(b);
        count.Text=number>0?$"Chapter {number} of {Chapters.Length-1}":"";
        if(number!=0)foot.Place(ActionButton("‹ Back",()=>ShowPage(number==Index?0:Index)));
        if(number>0) {
            if(number>1)right.Children.Add(ActionButton("Previous",()=>ShowPage(number-1)));
            if(number+1<Chapters.Length)right.Children.Add(ActionButton("Next",()=>ShowPage(number+1)));
        } else {
            if(canTour)right.Children.Add(Primary("Take a quick tour",()=>{tourRequested=true;Close();}));
            if(number==0)right.Children.Add(ActionButton("Browse all topics",()=>ShowPage(Index)));
        }
        if(number==0)body.Place(Scroll(Overview()));
        else if(number==Index){
            var directory=Ink.Grid("*,24,*");
            for(int i=0;i<2;i++){
                var list=new StackPanel{Spacing=4};
                int[] topics=i==0?[1,2,3,4,5,6,7,8]:[9,10,11,12,13,14,15];
                foreach(var n in topics) {
                    var row=Ink.Grid("40,*");
                    row.Place(Text(n.ToString("D2"),17,Wine,true));row.Place(Text(Chapters[n].Name,19,Blue,true),1);
                    var choice=Link(row,Chapters[n].Name,()=>ShowPage(n));
                    choice.Classes.Add("choice");choice.HorizontalAlignment=HorizontalAlignment.Stretch;
                    choice.Padding=new Thickness(4,6);list.Children.Add(choice);list.Children.Add(Rule());
                }
                directory.Place(list,i*2);
            }
            body.Place(Scroll(directory));
        }else{
            var spread=Ink.Grid("48*,52*");
            var copy=new StackPanel{Spacing=10,Margin=new Thickness(0,0,19,0)};
            copy.Children.Add(Caps("In the journal",Wine,18));
            copy.Children.Add(Text(item.Lead,21,Brown,true));
            copy.Children.Add(Text(item.Detail,19));
            copy.Children.Add(Flourish());
            copy.Children.Add(Link(Text("All chapters  ›",18,Blue,true),"All chapters",()=>ShowPage(Index)));
            spread.Place(Scroll(copy));
            var illustration=Ink.Grid(rows:"Auto,*,Auto");
            illustration.Margin=new Thickness(18,0,2,0);
            var route=Text(item.Route,20,Wine,true);
            route.TextAlignment=TextAlignment.Center;route.Margin=new Thickness(0,2,0,10);
            illustration.Place(route);
            var image=Picture(item.Picture);
            var open=Link(new Border{BorderBrush=Brush.Parse("#93612e"),BorderThickness=new Thickness(1),
                Padding=new Thickness(4),Child=new Image{Source=image,Stretch=Stretch.Uniform}},
                "Enlarge example",()=>Enlarge(item.Name,image));
            open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            open.VerticalContentAlignment=VerticalAlignment.Stretch;
            illustration.Place(open,row:1);
            var label=Text("Fictional example   ·   Enlarge  ›",17,Blue,true);
            illustration.Place(Link(label,"View larger",()=>Enlarge(item.Name,image)),row:2);
            spread.Place(illustration,1);body.Place(spread);
        }
        if(IsVisible && right.Children.LastOrDefault() is Button forward)forward.Focus();
    }
}
