using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace WarbandChronicle;

static class Verify
{
    public static void Run(AtlasWindow w, Preview data, string output)
    {
        Directory.CreateDirectory(output);
        var lines = new List<string>();
        static void Check(bool ok,string description) {
            if(!ok) throw new InvalidDataException(description);
        }

        void Capture(string name, int width=1366,int height=768)
        {
            var c = (Control)w.Content!;
            var size = new Size(width,height);
            w.Width=width; w.Height=height;
            w.ApplyTemplate();
            for(int i=0;i<2;i++) {
                foreach(var child in c.GetVisualDescendants().OfType<Control>().Reverse()) child.InvalidateMeasure();
                c.InvalidateMeasure();
                w.Measure(size);w.Arrange(new Rect(size));w.UpdateLayout();
                c.Measure(size);c.Arrange(new Rect(size));
                Dispatcher.UIThread.RunJobs();
            }
            var stamps = c.GetVisualDescendants().OfType<TextBlock>().Where(t=>t.Text==w.Current.Info.CampaignTime && t.Bounds.Width>0).ToList();
            Check(stamps.Count>0,name+" missing dateline");
            using var shot = new RenderTargetBitmap(new PixelSize(width,height),new Vector(96,96));
            shot.Render(c);
            shot.Save(Path.Combine(output,name+".png"),new PngBitmapEncoderOptions());
        }
        Capture("Synthetic");
        Capture("AtlasHD",1920,1080);
        w.Go(3);
        Capture("Holder");
        w.Switch(false);
        var real=data.Real.Sheets;
        int passed = 0;
        for(int i=0;i<real.Length;i++) {
            w.Go(i);
            Check(w.Current==real[i],"timeline isolation");
            foreach(var s in real[i].Locations) {
                Check(Relief.Located(s),"coordinate absent "+s.Name);
                var p=w.Chart.Screen(s);
                Check(p.X>=0 && p.X<=Chart.Wide && p.Y>=0 && p.Y<=Chart.High,"out of bounds "+s.Name);
                Check(w.Chart.Pick(p)?.Code==s.Code,"hit mismatch "+s.Name);
                var world=Relief.World(Relief.PointOf(s));
                Check(Math.Abs(world.X-s.X!.Value)<.0001 && Math.Abs(world.Y-s.Y!.Value)<.0001,"projection drift");
                passed++;
            }
            lines.Add($"Recorded {real[i].Info.CampaignTime} | {real[i].Locations.Length} locations, {real[i].Changes.Length} transfers.");
        }
        lines.Add($"Round trips and picking passed for {passed} saved positions.");
        Capture("Campaign");
        w.Chart.Magnify(2.25);
        Capture("Zoom");
        w.Switch(true);
        var demo = data.Demo.Sheets;
        for(int i=0;i<demo.Length;i++){
            var frame=demo[i];
            var transfers=i==0 ? Array.Empty<Transfer>(): Transfer.Between(demo[i-1].Locations,frame.Locations);
            Check(transfers.OrderBy(t=>t.Code).SequenceEqual(frame.Changes.OrderBy(t=>t.Code)),"stored transfer mismatch");
            Check(frame.Locations.All(s=>real[0].Index[s.Code].X==s.X && real[0].Index[s.Code].Y==s.Y),"geography drift");
            lines.Add($"Synthetic {i+1} | {frame.Changes.Count(t=>t.Kingdom!=null)} changes in control, {frame.Changes.Count(t=>t.Holder!=null)} changes of holder");
        }
        Check(demo.Any(d=>d.Changes.Any(t=>t.Kingdom!=null)) && demo.Any(d=>d.Changes.Length>0 && d.Changes.All(t=>t.Kingdom==null)),"missing scenario");
        w.Go(0);w.Toggle();w.Advance();w.Toggle();w.Advance();
        Check(w.FrameIndex==1 && !w.Playing,"pause");
        w.Toggle();w.Switch(false);
        Check(!w.Playing && !w.Path.Synthetic && w.FrameIndex==0,"timeline reset");
        w.Switch(true);w.Toggle();
        for(int i=2;i<demo.Length;i++){w.Advance(); Check(w.Current==demo[i],"incorrect chronological step");}
        Check(!w.Playing,"did not stop at last entry");
        w.Toggle();Check(w.Playing && w.FrameIndex==0,"replay");
        w.Go(3);w.Go(2);Check(!w.Playing && w.Current==demo[2],"backward seek");
        lines.Add("Passed pause, replay, step, backward seek, timeline switch, automatic stop and recorded transfer checks.");
        File.WriteAllLines(Path.Combine(output,"checks.txt"),lines);
    }
}
