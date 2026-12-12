using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;
using System.Xml.Linq;

namespace WarbandChronicle;

// Static artwork sits behind the native controls. Compose it once at double resolution.
static class BookArt
{
    static Stream Asset(string name) => AssetLoader.Open(new Uri($"avares://WarbandChronicle/Assets/{name}"));

    public static Control Crest()
    {
        using var stream = Asset("crest.svg");
        var shield = new Canvas { Width = 42, Height = 52 };
        foreach (var element in XDocument.Load(stream).Root!.Elements()) {
            shield.Children.Add(new Avalonia.Controls.Shapes.Path {
                Data = Geometry.Parse(element.Attribute("d")!.Value),
                Fill = Brush.Parse(element.Attribute("fill")!.Value),
                Stroke = element.Attribute("stroke") is { } stroke ? Brush.Parse(stroke.Value) : null,
                StrokeThickness = (int?)element.Attribute("stroke-width") ?? 0
            });
        }
        return new Viewbox { Child = shield, Width = 38, Height = 48 };
    }

    static Bitmap Surface(int width, int height, Action<SKCanvas> paint)
    {
        var result = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96),
            PixelFormat.Bgra8888, AlphaFormat.Premul);
        using var buffer = result.Lock();
        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Bgra8888,
            SKAlphaType.Premul), buffer.Address, buffer.RowBytes);
        paint(surface.Canvas);
        surface.Canvas.Flush();
        return result;
    }

    public static readonly Bitmap Wood = Surface(1440, 900, canvas => {
        using var shade = SKShader.CreateRadialGradient(new SKPoint(720, 450), 860,
            [SKColor.Parse("503326"), SKColor.Parse("1c110d")], SKShaderTileMode.Clamp);
        using var brush = new SKPaint { Shader = shade };
        canvas.DrawPaint(brush);
        using var grain = SKShader.CreatePerlinNoiseFractalNoise(.012f, .38f, 4, 19);
        brush.Shader = grain;
        brush.Color = new SKColor(255, 255, 255, 120);
        brush.BlendMode = SKBlendMode.Luminosity;
        canvas.DrawPaint(brush);
    });

    static void Fade(SKCanvas canvas, float x, float y, float w, float h, bool vertical,
                     string[] colors, float[] stops, SKBlendMode mode = SKBlendMode.SrcOver)
    {
        using var shader = SKShader.CreateLinearGradient(new SKPoint(x, y),
            new SKPoint(vertical ? x : x + w, vertical ? y + h : y),
            colors.Select(SKColor.Parse).ToArray(), stops, SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, BlendMode = mode };
        canvas.DrawRect(x, y, w, h, paint);
    }

    public static readonly Bitmap Paper = Surface(2368, 1130, canvas => {
        const float width = 1184, height = 565, fold = width * .32f, page = width - fold;
        canvas.Scale(2);
        canvas.Clear(SKColor.Parse("f5e6c5"));
        using var textureFile = Asset("Pergament.2.jpg");
        using var paper = SKImage.FromEncodedData(textureFile);
        using var multiply = new SKPaint { BlendMode = SKBlendMode.Multiply };
        var linear = new SKSamplingOptions(SKFilterMode.Linear);
        foreach (var area in new[] { new SKRect(0, 0, fold, height), new SKRect(fold, 0, width, height) }) {
            float scale = Math.Max(area.Width / paper.Width, height / paper.Height);
            canvas.Save();
            canvas.ClipRect(area);
            canvas.DrawImage(paper, SKRect.Create(area.Left, 0, paper.Width * scale, paper.Height * scale), linear, multiply);
            canvas.Restore();
        }

        Fade(canvas, 0, 0, fold, height, false,
            ["2e95602a","0095602a","00a97d43","3ba97d43","596e441e","ac311601"], [0,.16f,.77f,.90f,.97f,1]);
        Fade(canvas, fold, 0, page, height, false,
            ["ad381902","4299692f","0099692f","00b27a39","30b27a39"], [0,.03f,.12f,.90f,1]);
        Fade(canvas, 0, 0, width, height, true, ["32733c14","00733c14","00733c14","32733c14"], [0,.05f,.95f,1]);
        Fade(canvas, 0, 0, width, height, false, ["26733c14","00733c14","00733c14","26733c14"], [0,.025f,.975f,1]);

        // Clip the illuminated border to the outer margin, then feather its four edges.
        using var leafFile = Asset("leaf.jpg");
        using var leaf = SKImage.FromEncodedData(leafFile);
        const float w = page * .135f, h = 358;
        canvas.Translate(width - page * .02f, height * .08f);
        canvas.Scale(-1, 1);
        var margin = SKRect.Create(0, 0, w, h);
        canvas.ClipRect(margin);
        canvas.SaveLayer(margin, multiply);
        canvas.DrawImage(leaf, SKRect.Create((1 - 4.61f) * w * .06f, (1 - 1.82f) * h * .31f,
            w * 4.61f, h * 1.82f), linear);
        string[] mask = ["00000000","ff000000","ff000000","00000000"];
        Fade(canvas, 0, 0, w, h, true, mask, [0,.05f,.94f,1], SKBlendMode.DstIn);
        Fade(canvas, 0, 0, w, h, false, mask, [0,.15f,.98f,1], SKBlendMode.DstIn);
        canvas.Restore();
    });
}
