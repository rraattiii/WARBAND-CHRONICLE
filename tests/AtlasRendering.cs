#!/usr/bin/env dotnet
#:property PublishAot=false
#:property RuntimeIdentifier=win-x64
#:property AssemblyName=Chronicle
#:property NuGetAudit=false
#:project ../Desktop/WarbandChronicle.csproj

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using WarbandChronicle;

class AtlasRenderingTests
{
    [STAThread]
    static void Main()
    {
        AppBuilder.Configure<App>().UseWin32().UseSkia().UseHarfBuzz().SetupWithoutStarting();
        int checks=0;
        void Check(bool condition,string issue) {
            if(!condition)throw new Exception(issue);
            checks++;
        }

        var north=new Kingdom(14,"north","Northern realm",0xff724426,false,0,1,1);
        var south=new Kingdom(15,"south","Southern realm",0xff3f9954,false,0,2,2);
        var town=new Settlement("town","Hill Town","Town",14,north.Name,0,"player","Traveller",
            50,1,null,null,null,0,null,null,null,4,20,null,null,null);
        var village=town with { Code="port",Name="Seaport",Kind="Village",X=84 };
        var next=town with { Lord=3,OwnerCode="visitor",OwnerName="Visitor" };
        var transfer=next with { FactionId=south.Id,Kingdom=south.Name };
        var renamed=south with { Name="New South",Colour=0xffc29935 };
        Sheet Page(int n,Settlement place,Kingdom realm) => new(
            Sheet.Empty.Info with {Id=n,CampaignDate=$"1258-05-0{n}",CampaignTime="13:00"},
            [place,village],[north,realm],[]);
        var pages=new[]{Page(1,town,south),Page(2,next,south),Page(3,transfer,south),
            Page(4,transfer,south),Page(5,transfer,renamed)};
        using var map=new Relief(null,pages[0]);
        var atlas=new AtlasView(new(true,pages),map);
        var win=new Window {Content=atlas,Width=1360,Height=800};
        Button? Row(string name) {
            var size=new Size(1360,800);
            win.ApplyTemplate();
            win.Measure(size);
            win.Arrange(new Rect(size));
            win.UpdateLayout();
            return atlas.GetVisualDescendants().OfType<Button>()
                .FirstOrDefault(b=>AutomationProperties.GetName(b)==name);
        }
        var first=Row(north.Name);
        Check(first!=null && Row(south.Name)==null,"Kingdom with no lands");
        Check(atlas.Chart.Pick(new Point(-50,-50))==null,"Pointer away from all markers");
        var wash=map.Draw(pages[0]);
        bool detached=false;
        first!.DetachedFromVisualTree+=(_,_)=>detached=true;
        atlas.Go(1);
        Check(ReferenceEquals(wash,map.Draw(pages[1])),"Holder-only change repainted control");
        Check(Row(north.Name)==first && atlas.Current.Index["town"].Owner=="Visitor","Holder-only detail");
        Check(!detached,"An unchanged kingdom row left the visual tree");
        atlas.Go(2);
        var withDelta=Row(south.Name);
        Check(detached,"Changed kingdom rows should replace the previous controls");
        Check(withDelta!=null && !ReferenceEquals(wash,map.Draw(pages[2])),"New kingdom and map");
        atlas.Go(3);
        Check(Row(south.Name)!=null && Row(south.Name)!=withDelta,"Expired prior-save delta");
        atlas.Go(4);
        Check(Row(renamed.Name)!=null && Row(south.Name)==null,"Reused obsolete kingdom label");
        Check(!ReferenceEquals(map.Draw(pages[3]),map.Draw(pages[4])),"Colour changed");
        atlas.Highlight(south.Id);
        Check(atlas.FocusedKingdom==south.Id && atlas.Chosen==town.Code,"Focused kingdom");
        atlas.Go(0);
        Check(atlas.FocusedKingdom==null && Row(renamed.Name)==null,"Stepping back before kingdom");
        atlas.LoadTimeline(new(false,[]));
        Check(atlas.Chart.Pick(new Point(0,0))==null,"Empty timeline pointer");
        Check(Row(north.Name)==null && Row(south.Name)==null,"Stale kingdoms on empty timeline");
        atlas.LoadTimeline(new(true,pages));
        Check(Row(north.Name)!=null && Row(south.Name)==null,"Missing kingdoms after empty timeline");
        atlas.LoadTimeline(new(false,[new Sheet(pages[0].Info,[],[north,south],[])]));
        Check(Row(north.Name)==null && Row(south.Name)==null,"Stale kingdoms on empty register");
        Check(atlas.GetVisualDescendants().OfType<TextBlock>().Any(t=>t.Text=="No settlement information for this save."),
            "No explanation for missing settlement records");
        atlas.LoadTimeline(new(false,[new Sheet(pages[0].Info,[village],[north,south],[])]));
        Check(Row(north.Name)!=null && atlas.Chosen==null,"Selection should be empty without a default town");
        atlas.Select(village);
        Check(Row(north.Name)!=null && atlas.Chosen==village.Code,"Selecting a village should preserve the kingdom table");
        win.Close();
        Console.WriteLine($"Passed {checks} Atlas rendering checks.");
    }
}
