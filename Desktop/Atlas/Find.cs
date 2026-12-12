using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using static WarbandChronicle.Ink;

namespace WarbandChronicle;

sealed partial class AtlasView
{
    readonly Grid finder=new() {
        Width=562,Margin=new Thickness(0,35,0,0),
        HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,
        IsVisible=false
    };
    readonly StackPanel matches=new();
    readonly TextBox query=new() { Classes={"parchment"},PlaceholderText="Town, castle or village",MaxLength=80 };
    Settlement[] results=[];
    int highlight;
    const int PerPage=7;

    internal static Settlement[] Search(Sheet sheet,string text)
    {
        string term=text.Trim();
        return sheet.Locations.Where(s=>s.Name.Contains(term,StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(s=>s.Name.StartsWith(term,StringComparison.OrdinalIgnoreCase))
            .ThenBy(s=>s.Name,StringComparer.OrdinalIgnoreCase).ThenBy(s=>s.Code,StringComparer.Ordinal).ToArray();
    }

    Grid FindPanel()
    {
        var box=new StackPanel { Spacing=6 };
        var bar=Ink.Grid("*,Auto,Auto");
        bar.Place(Heading("Find a settlement",26));
        bar.Place(Link(Text("Clear     ",18,Blue,true),"Clear search",()=>{query.Text="";query.Focus();}),1);
        bar.Place(Link(Text("Close",18,Wine,true),"Close search",CloseFind),2);
        box.Children.Add(bar);
        box.Children.Add(query);
        box.Children.Add(matches);
        finder.Place(new Border {
            Background=new ImageBrush(BookArt.DialogPaper){Stretch=Stretch.Fill},
            BorderBrush=Leather,BorderThickness=new Thickness(4),BoxShadow=BoxShadows.Parse("0 6 18 0 #75351308")
        });
        box.Margin=new Thickness(25,18);
        finder.Place(box);
        query.TextChanged+=(_,_)=>{if(finder.IsVisible) Filter();};
        return finder;
    }

    internal void Find()
    {
        Stop();
        finder.IsVisible=true;
        Filter();
        query.Focus();
        query.SelectAll();
    }

    void CloseFind()
    {
        if(finder.IsVisible) Focus();
        finder.IsVisible=false;
        query.Text="";
        results=[];
        matches.Children.Clear();
    }

    void Filter()
    {
        results=Search(Current,query.Text??"");
        MoveTo(0);
    }

    static TextBlock Cell(string value, bool strong=false)
    {
        var t=Text(value,17,strong?Blue:Brown,strong,26);
        t.TextWrapping=TextWrapping.NoWrap;t.TextTrimming=TextTrimming.CharacterEllipsis;
        ToolTip.SetTip(t,value);
        return t;
    }

    internal void MoveTo(int index)
    {
        matches.Children.Clear();
        if(results.Length==0) {
            matches.Children.Add(Text("No settlements match that name.",18));
            return;
        }
        highlight=Math.Clamp(index,0,results.Length-1);
        int first=highlight/PerPage*PerPage,last=Math.Min(first+PerPage,results.Length);
        for(int j=first;j<last;j++) {
            int at=j;
            var s=results[j];
            var row=Ink.Grid("232,85,*");
            row.Margin=new Thickness(6,3);
            row.Place(Cell(s.Name,true));row.Place(Cell(s.Kind),1);row.Place(Cell(Short(s.Kingdom)),2);
            var b=Link(row,s.Name+" "+s.Kind,()=>Choose(at));
            b.HorizontalAlignment=b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            if(j==highlight)b.Background=Brush.Parse("#398C3211");
            matches.Children.Add(b);
            matches.Children.Add(Rule());
        }
        var paging=Ink.Grid("Auto,*,Auto");
        var back=Link(Text("‹ Previous",17,Blue,true),"Previous results",()=>MoveTo(first-PerPage));
        var next=Link(Text("Next ›",17,Blue,true),"More results",()=>MoveTo(last));
        back.IsEnabled=first>0;next.IsEnabled=last<results.Length;
        var count=Text($"{first+1}–{last} of {results.Length}",17,Wine,true);
        count.HorizontalAlignment=HorizontalAlignment.Center;
        paging.Place(back);paging.Place(count,1);paging.Place(next,2);
        matches.Children.Add(paging);
    }

    internal void Choose(int at)
    {
        if(at<0 || at>=results.Length) return;
        var s=results[at];
        CloseFind();
        Select(s);
    }

    void FindKey(KeyEventArgs e)
    {
        switch(e.Key) {
            case Key.Up: MoveTo(highlight-1);break;
            case Key.Down: MoveTo(highlight+1);break;
            case Key.PageUp: MoveTo(highlight-PerPage);break;
            case Key.PageDown: MoveTo(highlight+PerPage);break;
            case Key.Enter: Choose(highlight);break;
            case Key.Escape: CloseFind();break;
            default:return;
        }
        e.Handled=true;
    }
}
