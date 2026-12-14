using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using static WarbandChronicle.Ink;

namespace WarbandChronicle;

sealed partial class JournalWindow
{
    readonly Grid exampleStage=Ink.Grid(rows:"Auto,*");
    readonly Border instructions=new(){IsVisible=false,Background=Brush.Parse("#F1D8A9"),
        BorderBrush=Brush.Parse("#936438"),BorderThickness=new Thickness(0,0,0,3)};
    int tourStep=-1;
    bool beginTour,findAfterTour,returnToCampaign;
    Button? tourBadge;
    bool ReadingBook=>example?exampleStage.Children.Contains(book):Content==book;
    internal int TourStep=>tourStep;
    static readonly (string Prompt,string Found)[] Lessons=[
        ("Choose an earlier date on the left, or use Earlier save.","You’ve moved back through Marin’s campaign."),
        ("Open Character to see Marin’s progress.","Compare dates to see Marin gain levels and skills."),
        ("Open Army to check the company and its wages.","Try Morale or Provisions to see how the company is doing."),
        ("Open Realm to see the rulers and their lands.","Explore the kingdoms or open Settlements to see who holds each place."),
        ("Choose Atlas in Realm, then press Play.","Watch the borders change as the Reed Coast expands."),
        ("You’ve reached the end of the tour. Where next?","")
    ];

    void ObserveTour()
    {
        if(tourStep>=0)DrawTour();
    }

    internal void TourPage(int step)
    {
        if(!example || journal?.Entries.Length is not >0 || closed)return;
        tourStep=step;
        importKey.IsVisible=step!=5;
        if(tourBadge!=null)tourBadge.IsVisible=step<0;
        if(step<0) {
            instructions.IsVisible=false;
            instructions.Child=null;
            earlier.Classes.Remove("target");
            foreach(var key in sections)key.Classes.Remove("target");
            return;
        }
        if(step!=4 && !ReadingBook)BackToBook(null,false);
        if(step==0){tab=section=0;Select(journal.Entries.Length-1);}
        if(step==4 && ReadingBook && tab!=4){tab=4;RenderPage();}
        if(step==4 && ReadingBook && index>1)Select(1);
        if(step==5) {tab=section=0;Select(journal.Entries.Length-1);}
        DrawTour();
    }

    void DrawTour()
    {
        int step=tourStep;
        bool seen=step switch {
            0=>index<journal!.Entries.Length-1, 1=>tab==1, 2=>tab==2, 3=>tab==4,
            4=>!ReadingBook && atlas?.Playing==true, _=>false
        };
        earlier.Classes.Set("target",step==0 && !seen);
        for(int i=0;i<sections.Count;i++)
            sections[i].Classes.Set("target",!seen && i==(step switch {1=>1,2=>2,3=>4,_=>-1}));
        var row=Ink.Grid("*,Auto");
        row.Width=1120;
        row.Margin=new Thickness(14,6);
        var copy=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,14,0)};
        copy.Children.Add(Text($"Fictional example   ·   Step {step+1} of 6",17,Wine,true));
        var message=step==4 && !ReadingBook && !seen?"Press Play or Replay to watch the map change.":
            seen?Lessons[step].Found:Lessons[step].Prompt;
        copy.Children.Add(Text(message,19,Brown,true));
        row.Place(copy);
        var actions=Dialogs.Actions();
        actions.VerticalAlignment=VerticalAlignment.Center;
        void Key(string title,Action click,double width,bool lead=false){
            var b=MetalKey(title,click,18);
            b.Width=width;
            b.Classes.Set("selected",lead);
            actions.Children.Add(b);
        }
        void Minor(string label,Action click)=>actions.Children.Add(Link(Text(label,18,Blue,true),label,click));
        if(step<5){
            if(step>0)Minor("Restart",()=>TourPage(0));
            Minor("Skip tour",()=>TourPage(-1));
            if(step>0)Key("Previous",()=>TourPage(step-1),124);
            Key("Next",()=>TourPage(step+1),105,seen);
            if(!ReadingBook)Minor("Leave example",Close);
        }else{
            Minor("Previous",()=>TourPage(4));
            Key("Find my saves",()=>{findAfterTour=true;Close();},166,true);
            Key("Keep exploring",()=>TourPage(-1),171);
            Minor(returnToCampaign?"Back to campaign":"Back to welcome",Close);
        }
        row.Place(actions,1);
        instructions.Child=new Viewbox{Child=row,StretchDirection=StretchDirection.DownOnly};
        instructions.IsVisible=true;
    }
}
