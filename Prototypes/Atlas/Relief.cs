using System.Globalization;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;
using System.Runtime.InteropServices;

namespace WarbandChronicle;

// Original cartographic rendering. No Native textures or map tiles are bundled.
// The installed terrain table is optional and contributes relief and water only.
sealed class Relief
{
    public const int Width = 1600, Height = 1184;
    public static Point Project(float x, float y) => new((x + 194d) * 4, (150d - y) * 4);
    public static Point World(Point p) => new(p.X / 4 - 194, 150 - p.Y / 4);
    const int Pixels = Width * Height;
    readonly byte[] surface = new byte[Pixels];
    readonly float[] elevation = new float[Pixels];
    readonly int[] nearest = new int[Pixels];
    readonly float[] tone = new float[Pixels];
    readonly int[] water = new int[Pixels];
    readonly List<(int X, int Y, int Type)> signs = [];
    readonly (string Code, Point Position)[] sites;
    public bool HasTerrain { get; }
    public Relief(string? file, Sheet first)
    {
        sites = first.Locations.Where(Located).Select(s => (s.Code, PointOf(s))).ToArray();
        if (sites.Length == 0) throw new InvalidDataException("There are no usable locations.");
        if (File.Exists(file)) {
            ReadGround(file);
            HasTerrain = true;
        } else Array.Fill(surface, (byte)3);
        Compute();
    }

    public static bool Located(Settlement s) => s.X is float x && float.IsFinite(x) && s.Y is float y && float.IsFinite(y);
    public static Point PointOf(Settlement s) => Project(s.X!.Value, s.Y!.Value);

    void ReadGround(string file)
    {
        using var input = File.OpenText(file);
        string Next() => input.ReadLine() ?? throw new InvalidDataException("Incomplete terrain data.");
        static float Real(string n) => float.Parse(n, CultureInfo.InvariantCulture);
        int vertices = int.Parse(Next(), CultureInfo.InvariantCulture);
        if (vertices is <= 0 or > 1_000_000) throw new InvalidDataException("Invalid terrain vertex count.");
        var v = new (Point P, float Z)[vertices];
        for (int i = 0; i < vertices; i++) {
            var a = Next().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            v[i] = (Project(Real(a[0]), Real(a[1])), Real(a[2]));
        }
        int faces = int.Parse(Next(), CultureInfo.InvariantCulture);
        for (int i = 0; i < faces; i++) {
            var row = Next().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (row[2] != "3") continue;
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

    void Compute()
    {
        // Coast distance supplies the fine engraved lines along the shore.
        for (int i = 0; i < Pixels; i++) water[i] = surface[i] == 0 ? 100 : 0;
        for (int i = Width+1; i < Pixels; i++)
            water[i] = Math.Min(water[i], 1 + Math.Min(water[i-Width], water[i-1]));
        for (int i = Pixels-Width-2; i >= 0; i--)
            water[i] = Math.Min(water[i], 1 + Math.Min(water[i+Width], water[i+1]));

        // Calculate the illustrative nearest-settlement areas once. No territory
        // polygons or front lines are asserted to be facts in the save.
        Parallel.For(0, Height, new ParallelOptions { MaxDegreeOfParallelism = 4 }, y => {
            for (int x = 0; x < Width; x++) {
                int i = y * Width + x;
                int hash = unchecked((i*16807 ^ (i << 17)) * 134775813);
                double grain = ((hash >> 20) & 255)/255d - .5;
                double shade = grain*14 + Math.Sin(x*.045 + Math.Cos(y*.09))*2 + Math.Cos(y*.17+x*.07)*1.3;
                if (water[i] > 0) {
                    double d = water[i];
                    shade += d < 3 ? -60 : d < 25 ? 32 - d*.6 - (d is 9 or 18 ? 23 : 0) : 10;
                    if (d > 25 && (int)(y + 2*Math.Sin(x*.045 + y*.11)) % 15 == 0) shade -= 13;
                } else if (x > 3 && y > 3 && x < Width-4 && y < Height-4) {
                    float slope = elevation[i+3] + elevation[i+3*Width] - elevation[i-3] - elevation[i-3*Width];
                    shade += Math.Clamp(slope * 20, -56, 34) - Math.Clamp(elevation[i]*2,0,23);
                    if (surface[i] == 1 && (x + y*2)%8 < 2) shade -= 15;
                    if (surface[i] is 10 or 11 or 12 or 13) shade -= 9;
                }
                tone[i] = (float)shade;
                if (surface[i] is 0 or 8) continue;
                double best = double.MaxValue;
                for (int j = 0; j < sites.Length; j++) {
                    var q = sites[j].Position;
                    double dx = x-q.X, dy = y-q.Y;
                    double dist = dx*dx+dy*dy;
                    if (dist < best) { best = dist; nearest[i] = j; }
                }
            }
        });
        var random = new Random(161);
        for (int y = 14; y < Height-14; y+=12) {
            for (int x = 14; x < Width-14; x+=14) {
                int px = x + random.Next(9), py = y + random.Next(7);
                int i = py*Width + px;
                if (surface[i] == 1 && elevation[i] > 3 && random.Next(3) == 0) signs.Add((px,py,1));
                else if (surface[i] is 10 or 11 or 12 or 13 && random.Next(2)==0) signs.Add((px,py,2));
            }
        }
    }

    // Print inks keep the saved hues distinct on a yellow paper ground.
    public static SKColor Ink(uint colour) => colour switch {
        0xffee7744 => new(178,67,36), 0xffccbb99 => new(126,112,88),
        0xffcc99ff => new(119,69,146), 0xff33dddd => new(32,126,147),
        0xff33dd33 => new(53,117,57), 0xffdddd33 => new(187,133,19),
        _ => new((byte)(colour>>16), (byte)(colour>>8), (byte)colour)
    };
    static byte Limit(double n) => (byte)Math.Clamp(n, 0, 255);

    public Bitmap Draw(Sheet sheet)
    {
        int[] owners = sites.Select(s => sheet.Index.GetValueOrDefault(s.Code)?.FactionId ?? -1).ToArray();
        var colours = sheet.Kingdoms.ToDictionary(k => k.Id, k => Ink(k.Colour));
        var wash = owners.Select(id => {
            var ink = colours.GetValueOrDefault(id, new SKColor(167,146,118));
            double alpha = id < 0 ? .11 : .49;
            return new SKColor(Limit(252+(ink.Red-252)*alpha),Limit(224+(ink.Green-224)*alpha),Limit(172+(ink.Blue-172)*alpha));
        }).ToArray();
        using var bitmap = new SKBitmap(Width, Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
        var buffer = new int[Pixels];
        for (int i = 0; i < Pixels; i++) {
            var c = wash[nearest[i]];
            float shade = tone[i];
            if (surface[i] is 0 or 8) c = surface[i] == 8 ? new(92,134,136) : new SKColor(140,169,161);
            else if (i > Width) {
                int id = owners[nearest[i]];
                if (surface[i-1] != 0 && owners[nearest[i-1]] != id ||
                    surface[i-Width] != 0 && owners[nearest[i-Width]] != id) shade -= 97;
                else if (i > Width*4 && (owners[nearest[i-3]] != id || owners[nearest[i-3*Width]] != id))
                    shade -= 31;
            }
            buffer[i] = unchecked((int)0xff000000) | Limit(c.Red+shade)<<16 | Limit(c.Green+shade)<<8 | Limit(c.Blue+shade);
        }
        Marshal.Copy(buffer, 0, bitmap.GetPixels(), buffer.Length);
        using var canvas = new SKCanvas(bitmap);
        using var pen = new SKPaint { IsAntialias=true, Color=new SKColor(66,48,25,128), StrokeWidth=1.4f };
        foreach (var (x,y,kind) in signs) {
            if (kind == 1) {
                canvas.DrawLine(x-10,y+5,x,y-10,pen);
                canvas.DrawLine(x,y-10,x+10,y+5,pen);
                for (int j=0;j<4;j++) canvas.DrawLine(x+j*2,y-9+j*3,x+j*2-3,y+4,pen);
            } else {
                canvas.DrawLine(x,y-6,x,y+5,pen);
                for(int d=-3;d<=2;d+=3) {
                    canvas.DrawLine(x,y+d-2,x-4,y+d+2,pen);
                    canvas.DrawLine(x,y+d-2,x+4,y+d+2,pen);
                }
            }
        }
        canvas.Flush();
        return new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Opaque, bitmap.GetPixels(),
            new PixelSize(Width,Height),new Vector(96,96), bitmap.RowBytes);
    }
}
