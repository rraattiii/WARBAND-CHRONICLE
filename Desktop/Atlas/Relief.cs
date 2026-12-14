using System.Globalization;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;
using System.Runtime.InteropServices;

namespace WarbandChronicle;

// Original cartographic rendering. No Native textures or map tiles are bundled.
// The installed terrain table is optional and contributes relief and water only.
sealed class Relief : IDisposable
{
    public const int Width = 1600, Height = 1184;
    public static Point Project(float x, float y) => new((x + 194d) * 4, (150d - y) * 4);
    public static Point World(Point p) => new(p.X / 4 - 194, 150 - p.Y / 4);
    const int Pixels = Width * Height;
    readonly byte[] surface = new byte[Pixels];
    readonly int[] nearest = new int[Pixels];
    // Only pixels close to a settlement boundary can change boundary shading.
    readonly bool[] border = new bool[Pixels];
    readonly float[] tone = new float[Pixels];
    readonly List<(int X, int Y, int Type, float Size, float Tilt)> signs = [];
    readonly (string Code, Point Position)[] sites;
    public bool HasTerrain { get; }
    public Relief(string? file, Sheet? first, bool example = false)
    {
        sites = (first??Sheet.Empty).Locations.Where(Located).OrderBy(s => s.Code,StringComparer.Ordinal).Select(s => (s.Code, PointOf(s))).ToArray();
        var elevation = new float[Pixels];
        if (example) {
            // The Reed Coast is original geography, independent of any game installation.
            Parallel.For(0,Height,new ParallelOptions {MaxDegreeOfParallelism=4},y=>{
                double river=790+122*Math.Cos(.008*y)+18*Math.Cos(.04*y);
                double shore=.05*Math.Sin(.047*y), wave=Math.Cos(y*.018);
                for(int x=0;x<Width;x++){
                    int i=y*Width+x;
                    double bend=Math.Sin(x*.019+y*.009);
                    double coast=Math.Pow((x-795)/774d,2)+Math.Pow((y-584)/560d,2)
                        +.11*bend+shore+.02*Math.Cos(.13*x);
                    double ridge=bend+wave+.28*Math.Sin(.12*x-.06*y);
                    elevation[i]=(float)Math.Max(0,5*ridge);
                    surface[i]=(byte)(coast>1 ? 0 : Math.Abs(x-river)<5 ? 8 : ridge>1.32 ? 1 : ridge<-.85 ? 10 : 3);
                }
            });
            foreach(var site in sites) {
                int cx=(int)site.Position.X,cy=(int)site.Position.Y;
                for(int y=Math.Max(0,cy-58);y<Math.Min(Height,cy+58);y++)
                for(int x=Math.Max(0,cx-58);x<Math.Min(Width,cx+58);x++)
                    if(surface[y*Width+x]==0 && (x-cx)*(x-cx)+(y-cy)*(y-cy)<2800)
                        surface[y*Width+x]=3;
            }
            HasTerrain=true;
        } else if (File.Exists(file)) {
            try {
                ReadGround(file, elevation);
                HasTerrain = true;
            } catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException
                or FormatException or OverflowException or IndexOutOfRangeException) {
                Array.Clear(elevation);
            }
        }
        if (!HasTerrain) Array.Fill(surface, (byte)3);
        Compute(elevation);
        Parallel.For(0,Height,new ParallelOptions {MaxDegreeOfParallelism=4}, y=>{
            for(int x=0;x<Width;x++) {
                int i=y*Width+x, site=nearest[i];
                border[i]=site>=0 && ((x>0 && nearest[i-1]!=site) || (y>0 && nearest[i-Width]!=site)
                    || (x>=3 && nearest[i-3]!=site) || (y>=3 && nearest[i-3*Width]!=site)
                    || (x+2<Width && nearest[i+2]!=site) || (y+2<Height && nearest[i+2*Width]!=site));
            }
        });
    }

    public static bool Located(Settlement s) => s.X is float x && float.IsFinite(x) && s.Y is float y && float.IsFinite(y);
    public static Point PointOf(Settlement s) => Project(s.X!.Value, s.Y!.Value);

    void ReadGround(string file, float[] elevation)
    {
        using var input = File.OpenText(file);
        string Next() => input.ReadLine() ?? throw new InvalidDataException("Incomplete terrain data.");
        static float Real(string n) => float.Parse(n, CultureInfo.InvariantCulture) is var f && float.IsFinite(f) ? f : throw new InvalidDataException();
        int vertices = int.Parse(Next(), CultureInfo.InvariantCulture);
        if (vertices is <= 0 or > 1_000_000) throw new InvalidDataException("Invalid terrain vertex count.");
        var v = new (Point P, float Z)[vertices];
        for (int i = 0; i < vertices; i++) {
            var a = Next().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            v[i] = (Project(Real(a[0]), Real(a[1])), Real(a[2]));
        }
        int faces = int.Parse(Next(), CultureInfo.InvariantCulture);
        if (faces is <= 0 or > 2_000_000) throw new InvalidDataException();
        for (int i = 0; i < faces; i++) {
            var row = Next().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (row[2] != "3") throw new InvalidDataException();
            var a = v[int.Parse(row[3])]; var b = v[int.Parse(row[4])]; var c = v[int.Parse(row[5])];
            int left = Math.Max(0, (int)Math.Min(a.P.X, Math.Min(b.P.X,c.P.X)));
            int right = Math.Min(Width-1, (int)Math.Max(a.P.X, Math.Max(b.P.X,c.P.X)));
            int top = Math.Max(0, (int)Math.Min(a.P.Y, Math.Min(b.P.Y,c.P.Y)));
            int bottom = Math.Min(Height-1, (int)Math.Max(a.P.Y, Math.Max(b.P.Y,c.P.Y)));
            if (right < left || bottom < top) continue;
            byte kind = byte.Parse(row[0]);
            var u = b.P - a.P;
            var w = c.P - a.P;
            double determinant = u.X*w.Y - w.X*u.Y;
            if (Math.Abs(determinant) < 1e-6) continue;
            for (int y = top; y <= bottom; y++)
                for (int x = left; x <= right; x++) {
                    double dx = x-a.P.X, dy = y-a.P.Y;
                    double r = (dx*w.Y-dy*w.X)/determinant, s = (dy*u.X-dx*u.Y)/determinant;
                    if (r < -1e-6 || s < -1e-6 || r+s > 1.000001) continue;
                    int offset = y*Width + x;
                    surface[offset] = kind;
                    elevation[offset] = (float)(a.Z + r*(b.Z-a.Z) + s*(c.Z-a.Z));
                }
        }
    }

    // Two reversible shears in world space. Apply them to sites and samples
    // alike. Coastline, terrain and drawn markers keep their original coordinates.
    static double Offset(double t) => 6.6*Math.Sin(t*.044) + 2.7*Math.Sin(t*.108+.9)
        + 1.1*Math.Sin(t*.239+1.4) + .42*Math.Sin(t*.49);
    static Point Warp(Point p)
    {
        var x = p.X + Offset(p.Y);
        return new Point(x,p.Y + Offset(x+103));
    }

    void Compute(float[] elevation)
    {
        var water = new byte[Pixels];
        // A limited distance transform on sea only. Never wrap rows.
        for(int i=0;i<Pixels;i++) water[i] = surface[i]==0 ? (byte)64 : (byte)0;
        for(int y=0;y<Height;y++) for(int x=0;x<Width;x++) {
            int i=y*Width+x;
            if (x>0 && water[i]>water[i-1]+1) water[i]=(byte)(water[i-1]+1);
            if (y>0 && water[i]>water[i-Width]+1) water[i]=(byte)(water[i-Width]+1);
        }
        for(int y=Height-1;y>=0;y--) for(int x=Width-1;x>=0;x--) {
            int i=y*Width+x;
            if (x<Width-1 && water[i]>water[i+1]+1) water[i]=(byte)(water[i+1]+1);
            if (y<Height-1 && water[i]>water[i+Width]+1) water[i]=(byte)(water[i+Width]+1);
        }
        var positions=sites.Select(s=>Warp(s.Position)).ToArray();
        // All samples on a scan line share the first shear.
        var shift=Enumerable.Range(0,Height).Select(y=>Offset(y)).ToArray();
        Array.Fill(nearest,-1);
        // For each tile retain every possible winner. A warped sample is
        // within 40px of its unwarped tile centre (16 + 11 on each axis).
        const int tile = 32;
        Parallel.For(0, Height/tile, new ParallelOptions { MaxDegreeOfParallelism = 4 }, row => {
            var candidates=new List<int>();
            int y0=row*tile;
            for(int x0=0;x0<Width;x0+=tile) {
                var centre=new Point(x0+16,y0+16);
                double radius=double.PositiveInfinity;
                foreach(var q in positions) radius=Math.Min(radius,((Vector)(centre-q)).Length);
                candidates.Clear();
                for(int j=0;j<positions.Length;j++)
                    if(((Vector)(centre-positions[j])).Length<=radius+80) candidates.Add(j);
                for(int y=y0;y<y0+tile;y++)
                for(int x=x0;x<x0+tile;x++) {
                    int i=y*Width+x;
                    int hash=unchecked((i*16807 ^ (i << 17)) * 134775813);
                    double grain=((hash >> 20)&255)/255d-.5;
                    double shade=grain*15+Math.Sin(x*.045+Math.Cos(y*.09))*2+Math.Cos(y*.17+x*.07)*1.3;
                    if (surface[i]==0) {
                        int d=water[i];
                        shade+=d<=2 ? -64 : d<30 ? 34-d*.8-(d is 7 or 14 or 23 ? 26 : 0) : 8;
                        if(d>26 && (int)(y+2*Math.Sin(x*.045+y*.11))%15==0) shade-=13;
                    } else if (surface[i]==8) {
                        if(x>0 && y>0 && (surface[i-1]!=8 || surface[i-Width]!=8)) shade-=25;
                    } else {
                        if (x>4 && y>4 && x<Width-5 && y<Height-5) {
                            float slope=elevation[i+4]+elevation[i+4*Width]-elevation[i-4]-elevation[i-4*Width];
                            shade+=Math.Clamp(slope*18,-54,38)-Math.Clamp(elevation[i]*2,0,22);
                            if(surface[i]==1 && (x+2*y)%9<2) shade-=12;
                            if(surface[i] is >=10 and <=13) shade-=10;
                            if(surface[i-1]==8 || surface[i-Width]==8 || surface[i+1]==8 || surface[i+Width]==8) shade-=29;
                        }
                        double xx=x+shift[y];
                        var p=new Point(xx,y+Offset(xx+103));
                        double best=double.MaxValue;
                        foreach (int j in candidates) {
                            double dx=p.X-positions[j].X,dy=p.Y-positions[j].Y;
                            double dist=dx*dx+dy*dy;
                            if(dist<best){best=dist;nearest[i]=j;}
                        }
                    }
                    tone[i]=(float)shade;
                }
            }
        });
        var random=new Random(161);
        for(int y=14;y<Height-26;y+=13)
        for(int x=14;x<Width-26;x+=16) {
            int px=x+random.Next(12),py=y+random.Next(9),i=py*Width+px;
            if (surface[i]==1 && elevation[i]>3 && random.Next(5)<3) {
                signs.Add((px,py,1,.62f+random.NextSingle()*.54f,random.NextSingle()*5-2.5f));
            } else if(surface[i] is >=10 and <=13 && random.Next(4)!=0) {
                for(int j=0;j<3;j++) {
                    int tx=px+(j-1)*6,ty=py+random.Next(-5,6);
                    if(surface[ty*Width+tx] is >=10 and <=13)
                        signs.Add((tx,ty,2,.58f+random.NextSingle()*.47f,random.NextSingle()*2-1));
                }
            }
        }
    }

    internal bool Aligned(Settlement s) {
        var p=PointOf(s);
        int i=(int)Math.Round(p.Y)*Width+(int)Math.Round(p.X);
        return nearest[i]>=0 && sites[nearest[i]].Code==s.Code;
    }
    internal bool WaterClear => Enumerable.Range(0,Pixels).All(i=>surface[i] is not (0 or 8) || nearest[i]<0);
    internal bool SamePartition(Relief other) => nearest.AsSpan().SequenceEqual(other.nearest);

    // Print inks keep the saved hues distinct on a yellow paper ground.
    public static SKColor Ink(uint colour) => colour switch {
        0xffee7744 => new(178,67,36), 0xffccbb99 => new(126,112,88),
        0xffcc99ff => new(119,69,146), 0xff33dddd => new(32,126,147),
        0xff33dd33 => new(53,117,57), 0xffdddd33 => new(187,133,19),
        _ => new((byte)(colour>>16), (byte)(colour>>8), (byte)colour)
    };
    static byte Limit(double n) => (byte)Math.Clamp(n, 0, 255);

    // Normalize luminosity without losing the hue of custom or near-black banners.
    // The register is ordered by stable IDs, including dormant factions. Names and
    // settlement ownership never affect the choice between similar swatches.
    internal static Dictionary<int,SKColor> Palette(IEnumerable<Kingdom> kingdoms)
    {
        Dictionary<int,SKColor> result=[];
        foreach(var k in kingdoms.OrderBy(k=>k.Id)) {
            var ink=Ink(k.Colour);
            double light=.27*ink.Red+.61*ink.Green+.12*ink.Blue;
            double offset=Math.Clamp(light,90,159)-light;
            double range=Math.Max(ink.Red,Math.Max(ink.Green,ink.Blue))-Math.Min(ink.Red,Math.Min(ink.Green,ink.Blue));
            double strength=range>145 ? 145/range : 1;
            double Tone(byte channel)=>light+offset+(channel-light)*strength;
            static int Distance(SKColor a,SKColor b) {
                int r=a.Red-b.Red,g=a.Green-b.Green,b1=a.Blue-b.Blue;
                return r*r+g*g+b1*b1;
            }
            var best=ink;
            int separation=-1;
            foreach(int shift in new[]{0,49,-49,82,-82}) {
                var candidate=new SKColor(Limit(Tone(ink.Red)+shift),Limit(Tone(ink.Green)+shift),Limit(Tone(ink.Blue)+shift));
                int nearest=result.Count==0 ? int.MaxValue : result.Values.Min(c=>Distance(c,candidate));
                if(nearest>separation) { best=candidate; separation=nearest; }
                if(nearest>=62*62)break;
            }
            result[k.Id]=best;
        }
        return result;
    }

    // Only political control and emphasis change the wash. Holder changes
    // reuse the same image. Six recent views bound memory during playback.
    internal const int MaxImages=6;
    readonly List<(string Key, Bitmap Image)> recent=[];
    SKBitmap? ornaments;
    internal int Cached => recent.Count;
    public void Dispose()
    {
        foreach(var item in recent) item.Image.Dispose();
        recent.Clear();
        ornaments?.Dispose();
        ornaments=null;
    }

    public Bitmap Draw(Sheet sheet, int? focus=null)
    {
        int[] owners=sites.Select(s=>sheet.Index.GetValueOrDefault(s.Code)?.FactionId ?? -1).ToArray();
        var key=focus+"|"+string.Join(',',owners)+"|"+string.Join(',',sheet.Kingdoms.Select(k=>$"{k.Id}/{k.Colour}"));
        int found=recent.FindIndex(entry=>entry.Key==key);
        if(found>=0) {
            var hit=recent[found];
            recent.RemoveAt(found);
            recent.Add(hit);
            return hit.Image;
        }
        using var bitmap=new SKBitmap(Width,Height,SKColorType.Bgra8888,SKAlphaType.Opaque);
        Paint(bitmap,sheet,owners,focus);
        var image=new Bitmap(PixelFormat.Bgra8888,AlphaFormat.Opaque,bitmap.GetPixels(),
            new PixelSize(Width,Height),new Vector(96,96),bitmap.RowBytes);
        recent.Add((key,image));
        if(recent.Count>MaxImages) {recent[0].Image.Dispose();recent.RemoveAt(0);}
        return image;
    }

    // The print renderer owns a separate Relief and one reusable destination.
    // It never constructs UI bitmaps or populates the interactive cache.
    internal void PaintPlate(SKBitmap bitmap,Sheet sheet,bool political) =>
        Paint(bitmap,sheet,sites.Select(s=>political ? sheet.Index.GetValueOrDefault(s.Code)?.FactionId ?? -1 : -1).ToArray(),null);

    void Paint(SKBitmap bitmap,Sheet sheet,int[] owners,int? focus)
    {
        var colours=Palette(sheet.Kingdoms);
        var wash=owners.Select(id=>{
            var ink=colours.GetValueOrDefault(id,new SKColor(167,146,118));
            double alpha=id<0 ? .1 : focus==null ? .41 : focus==id ? .54 : .15;
            return new SKColor(Limit(252+(ink.Red-252)*alpha),Limit(224+(ink.Green-224)*alpha),Limit(172+(ink.Blue-172)*alpha));
        }).ToArray();
        // Both the export plate and the interactive map are packed BGRA.
        // Fill disjoint rows directly, saving a second full-size pixel buffer.
        if(bitmap.Width!=Width || bitmap.Height!=Height || bitmap.ColorType!=SKColorType.Bgra8888)
            throw new ArgumentException("Unexpected map format.",nameof(bitmap));
        int stride=bitmap.RowBytes;
        Parallel.For(0,Height,new ParallelOptions {MaxDegreeOfParallelism=4}, y=>{
            var row=MemoryMarshal.Cast<byte,int>(bitmap.GetPixelSpan().Slice(y*stride,Width*4));
            for(int x=0;x<Width;x++) {
                int i=y*Width+x, site=nearest[i];
                float shade=tone[i];
                SKColor c;
                if(surface[i]==0) c=new(140,169,161);
                else if(surface[i]==8) c=new(83,129,145);
                else if(site<0) c=new(237,212,168);
                else {
                    c=wash[site];
                    if (border[i]) {
                        int id=owners[site];
                        bool Across(int j)=>nearest[j]>=0 && owners[nearest[j]]!=id;
                        if((x>0 && Across(i-1)) || (y>0 && Across(i-Width))) shade-=98;
                        else if((x>=3 && Across(i-3)) || (y>=3 && Across(i-3*Width))
                            || (x+2<Width && Across(i+2)) || (y+2<Height && Across(i+2))) shade-=24;
                    }
                }
                row[x]=unchecked((int)0xff000000) | Limit(c.Red+shade)<<16 | Limit(c.Green+shade)<<8 | Limit(c.Blue+shade);
            }
        });
        bitmap.NotifyPixelsChanged();
        using var canvas=new SKCanvas(bitmap);
        if(signs.Count>0) {
            ornaments ??= DrawRelief();
            canvas.DrawBitmap(ornaments,0,0,SKSamplingOptions.Default);
        }
        canvas.Flush();
    }

    // Forest and ridge strokes are independent of the changing political wash.
    SKBitmap DrawRelief()
    {
        var layer=new SKBitmap(Width,Height,SKColorType.Bgra8888,SKAlphaType.Premul);
        using var canvas=new SKCanvas(layer);
        canvas.Clear(SKColors.Transparent);
        using var pen=new SKPaint { IsAntialias=true,StrokeWidth=1.25f,StrokeCap=SKStrokeCap.Round };
        foreach(var (x,y,kind,size,tilt) in signs) {
            canvas.Save();
            canvas.Translate(x,y);
            canvas.Scale(size);
            if(kind==1) {
                pen.Color=new SKColor(73,50,30,146);
                canvas.DrawLine(-10,5,tilt-3,-6,pen);
                canvas.DrawLine(tilt-3,-6,tilt,-10,pen);
                canvas.DrawLine(tilt,-10,10,5,pen);
                for(int j=1;j<5;j++) canvas.DrawLine(tilt+(10-tilt)*j/5,-10+j*3,j*2-3,4,pen);
            } else {
                pen.Color=new SKColor(51,72,38,170);
                canvas.DrawLine(tilt,-6,0,6,pen);
                for(int d=-3;d<=3;d+=3) {
                    float w=3+d*.32f;
                    canvas.DrawLine(tilt*.5f,d-2,-w,d+2,pen);
                    canvas.DrawLine(tilt*.5f,d-2,w,d+2,pen);
                }
            }
            canvas.Restore();
        }
        canvas.Flush();
        return layer;
    }
}
