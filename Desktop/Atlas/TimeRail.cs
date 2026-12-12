using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using static WarbandChronicle.Ink;
using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

// The rail's position is an ancestry index, independent of elapsed campaign time.
// It owns no per-save controls. Labels are measured before being admitted.
sealed class TimeRail(Action<int> seek) : Control
{
    const double Inset=41;
    Timeline path=new(false,[]);
    int at, hover=-1;
    int[] events=[];
    bool dragging;
    static readonly Typeface Face = new(new FontFamily("avares://WarbandChronicle/Assets#Chronicle Semibold"));
    static readonly IBrush Pale=Brush.Parse("#FFF9D8"),Dark=Brush.Parse("#451F14");
    static readonly Pen Edge=new(Gold,1.5),Track=new(Gold,2),Rest=new(Brush.Parse("#B9955F"),2);
    internal readonly List<Rect> Labels=[];

    internal void Show(Timeline line,int current,int[] changes)
    {
        if(path!=line) {
            ToolTip.SetTip(this,null);
            hover=-1;
        }
        path=line;at=current;events=changes;
        IsEnabled=line.Last>0;
        InvalidateVisual();
    }

    internal double Position(int index) => path.Last<=0 ? Bounds.Width/2 :
        Inset+(Bounds.Width-2*Inset)*index/path.Last;
    internal int Index(double x) => path.Last<=0 ? 0 : Math.Clamp(
        (int)Math.Round((x-Inset)*path.Last/Math.Max(1,Bounds.Width-2*Inset)),0,path.Last);
    internal void Seek(double x) {
        if(path.Last>0) seek(Index(x));
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if(!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)return;
        dragging=true;e.Pointer.Capture(this);Seek(e.GetPosition(this).X);e.Handled=true;
    }
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if(path.Last<0)return;
        int target=Index(e.GetPosition(this).X);
        if(dragging && target!=at)seek(target);
        if(hover==target)return;
        hover=target;
        var info=path.Sheets[target].Info;
        ToolTip.SetTip(this,$"{Date(info.CampaignDate)}   {info.CampaignTime}    ·    Save {target+1} of {path.Sheets.Length}");
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if(!dragging)return;
        dragging=false;e.Pointer.Capture(null);Seek(e.GetPosition(this).X);
    }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)=>dragging=false;

    public override void Render(DrawingContext dc)
    {
        Labels.Clear();
        if(path.Last<0)return;
        double from=Position(0),to=Position(path.Last),here=Position(at);
        dc.DrawLine(Rest,new Point(from,11),new Point(to,11));
        dc.DrawLine(Track,new Point(from,11),new Point(here,11));
        void Mark(int index,double r,IBrush fill) {
            var p=new Point(Position(index),11);
            using var turn=dc.PushTransform(Matrix.CreateRotation(Math.PI/4,p));
            dc.DrawRectangle(fill,Edge,new Rect(p.X-r,p.Y-r,r*2,r*2));
        }
        if(path.Last<=30) {
            for(int i=0;i<=path.Last;i++) if(i!=at) Mark(i,3.2,i<at?Gold:Dark);
        } else {
            double previous=-100;
            foreach(int i in events) {
                if(Position(i)-previous<9)continue;
                Mark(i,2.6,Wine);previous=Position(i);
            }
        }
        Mark(at,5.6,Wine);

        var first=path.Sheets[0].Info;
        bool sameDay=first.CampaignDate==path.Sheets[^1].Info.CampaignDate;
        bool years=first.CampaignDate[..4]!=path.Sheets[^1].Info.CampaignDate[..4];
        void Label(int index)
        {
            var info=path.Sheets[index].Info;
            string day=Date(info.CampaignDate);
            string stamp=sameDay ? info.CampaignTime : years ? day : day.Split(',')[0];
            bool repeat=(index>0 && path.Sheets[index-1].Info.CampaignDate==info.CampaignDate) ||
                (index<path.Last && path.Sheets[index+1].Info.CampaignDate==info.CampaignDate);
            if(!sameDay && repeat) stamp+=" · "+info.CampaignTime;
            var glyph=new FormattedText(stamp,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,Face,16,index==at?Pale:Gold);
            double x=Math.Clamp(Position(index)-glyph.Width/2,7,Math.Max(7,Bounds.Width-glyph.Width-7));
            var rect=new Rect(x,19,glyph.Width,glyph.Height).Inflate(new Thickness(10,0));
            if(Labels.Any(box=>box.Intersects(rect)))return;
            Labels.Add(rect);
            dc.DrawText(glyph,new Point(x,19));
        }
        Label(at);
        if(path.Last==0)return;
        int steps=Math.Clamp((int)(Bounds.Width/(sameDay ? 90 : years ? 157:120)),1,path.Last);
        for(int i=0;i<=steps;i++) {
            int index=(int)Math.Round((double)i*path.Last/steps);
            if(index!=at)Label(index);
        }
    }
}
