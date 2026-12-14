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

    static Bitmap Surface(int width, int height, Action<SKCanvas> paint, int bands=1)
    {
        var result = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96),
            PixelFormat.Bgra8888, AlphaFormat.Premul);
        using var buffer = result.Lock();
        var address=buffer.Address;
        int stride=buffer.RowBytes;
        void Render(int band)
        {
            int y=band*height/bands, bottom=(band+1)*height/bands;
            using var surface = SKSurface.Create(new SKImageInfo(width, bottom-y, SKColorType.Bgra8888,
                SKAlphaType.Premul), address+y*stride, stride);
            surface.Canvas.Translate(0,-y);
            paint(surface.Canvas);
            surface.Canvas.Flush();
        }
        if(bands==1) Render(0);
        else Parallel.For(0,bands,Render);
        return result;
    }

    // The grain is horizontal. Sample along its slow axis at one third resolution
    // while retaining all 900 scan lines across the grain. The expensive noise
    // shader can run on independent bands in the same coordinate system.
    public static Bitmap Wood => WoodCache.Value;
    static readonly Lazy<Bitmap> WoodCache = new(() => Surface(480, 900, canvas => {
        canvas.Scale(1f/3f, 1);
        using var shade = SKShader.CreateRadialGradient(new SKPoint(720, 450), 840,
            [SKColor.Parse("815031"), SKColor.Parse("382014"), SKColor.Parse("150C07")],
            [0,.76f,1], SKShaderTileMode.Clamp);
        using var brush = new SKPaint { Shader = shade };
        canvas.DrawPaint(brush);
        using var grain = SKShader.CreatePerlinNoiseFractalNoise(.012f, .38f, 4, 19);
        brush.Shader = grain;
        brush.Color = new SKColor(255, 255, 255, 116);
        brush.BlendMode = SKBlendMode.Luminosity;
        canvas.DrawPaint(brush);
    }, bands:4));

    static void Fade(SKCanvas canvas, float x, float y, float w, float h, bool vertical,
                     string[] colors, float[] stops, SKBlendMode mode = SKBlendMode.SrcOver)
    {
        using var shader = SKShader.CreateLinearGradient(new SKPoint(x, y),
            new SKPoint(vertical ? x : x + w, vertical ? y + h : y),
            colors.Select(SKColor.Parse).ToArray(), stops, SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, BlendMode = mode };
        canvas.DrawRect(x, y, w, h, paint);
    }

    // Decode the shared paper while the native window and wooden frame are
    // being built. The first paint still requires the finished, full-size sheet.
    static readonly Lazy<Task<Bitmap>> PaperCache = new(() => Task.Run(DrawPaper));
    public static void PreparePaper() => _ = PaperCache.Value;
    public static Bitmap Paper => PaperCache.Value.GetAwaiter().GetResult();

    static Bitmap DrawPaper() => Surface(2368, 1130, canvas => {
        const float width = 1184, height = 565, fold = width * .32f, page = width - fold;
        canvas.Scale(2);
        canvas.Clear(SKColor.Parse("f2dcad"));
        using var tint = new SKPaint { Color = SKColor.Parse("e6c892") };
        canvas.DrawRect(0, 0, fold, height, tint);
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
        string[] shadow = ["98572c0b","33804614","00804614","00804614","33804614","98572c0b"];
        Fade(canvas, 0, 0, width, height, true, shadow, [0,.012f,.065f,.935f,.988f,1]);
        Fade(canvas, 0, 0, width, height, false, shadow, [0,.006f,.032f,.968f,.994f,1]);
        Fade(canvas, fold-17, 0, 34, height, false, ["00381902","6c381902","00381902"], [0,.5f,1]);

        // Clip the illuminated border to the outer margin, then feather its four edges.
        using var leafFile = Asset("leaf.jpg");
        // The complete illuminated leaf occupies about 1000 × 1300 pixels
        // even on the double-resolution sheet. Decode the 2782 × 4000 JPEG
        // at half size to retain oversampling without the full-size raster.
        using var codec = SKCodec.Create(leafFile);
        using var decoded = SKBitmap.Decode(codec, codec.Info.WithSize(codec.GetScaledDimensions(.5f)));
        decoded.SetImmutable();
        using var leaf = SKImage.FromBitmap(decoded);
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

    public static Bitmap? LocalLogo()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(local)) return null;
        try {
            using var stream = File.OpenRead(Path.Combine(local, "Warband Chronicle", "title-logo.png"));
            if (stream.Length > 4 * 1024 * 1024) return null;
            using var codec = SKCodec.Create(new SKManagedStream(stream, false));
            if (codec == null || codec.EncodedFormat != SKEncodedImageFormat.Png ||
                codec.Info.Width > 4096 || codec.Info.Height > 2048) return null;
            stream.Position = 0;
            return new Bitmap(stream);
        } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) {
            return null;
        }
    }

    public static Bitmap Corner => CornerCache.Value;
    static readonly Lazy<Bitmap> CornerCache = new(() => Surface(231, 231, canvas => {
        canvas.Scale(3);
        using var paint = new SKPaint { IsAntialias = true };
        using var metal = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(74, 74),
            [SKColor.Parse("61452b"), SKColor.Parse("ebce96"), SKColor.Parse("745337"),
             SKColor.Parse("dab77d"), SKColor.Parse("503824")], [0,.18f,.37f,.6f,1], SKShaderTileMode.Clamp);
        using var plate = SKPath.ParseSvgPathData("M1 1H75L60 13H38L19 19L13 38V60L1 75Z");
        paint.Shader = metal;
        canvas.DrawPath(plate, paint);
        paint.Shader = null;
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 1;
        paint.Color = SKColor.Parse("271606");
        canvas.DrawPath(plate, paint);
        using var engraving = SKPath.ParseSvgPathData("M6 57V6H57M12 29Q14 14 29 12");
        paint.Color = SKColor.Parse("51321f");
        canvas.DrawPath(engraving, paint);
        foreach (var (x,y,r) in new[] { (10,10,5), (48,7,4), (7,48,4) }) {
            using var pin = SKShader.CreateRadialGradient(new SKPoint(x-r*.36f, y-r*.44f), r,
                [SKColor.Parse("fff5cf"), SKColor.Parse("372417")], SKShaderTileMode.Clamp);
            paint.Style = SKPaintStyle.Fill;
            paint.Shader = pin;
            canvas.DrawCircle(x,y,r,paint);
            paint.Shader = null;
            paint.Style = SKPaintStyle.Stroke;
            paint.Color = SKColor.Parse("412D19");
            canvas.DrawCircle(x,y,r,paint);
        }
    }));

    public static Bitmap Seal => SealCache.Value;
    static readonly Lazy<Bitmap> SealCache = new(() => Surface(108, 108, canvas => {
        canvas.Scale(3);
        using var paint = new SKPaint { IsAntialias = true };
        using var wax = SKShader.CreateRadialGradient(new SKPoint(17, 16), 16,
            [SKColor.Parse("74150b"), SKColor.Parse("aa3020"), SKColor.Parse("4b0702"),
             SKColor.Parse("a43121"), SKColor.Parse("671408")], [0,.64f,.7f,.87f,1], SKShaderTileMode.Clamp);
        paint.Color = SKColor.Parse("802b110b");
        canvas.DrawCircle(18,18,15.8f,paint);
        paint.Color = SKColors.White;
        paint.Shader = wax;
        canvas.DrawOval(new SKRect(1,1,32,32),paint);
        paint.Shader = null;
        paint.Color = SKColor.Parse("f1bd78");
        using var star = SKPath.ParseSvgPathData("M16.5 6 Q19 14 26.5 16.5 Q19 19 16.5 27 Q14 19 6.5 16.5 Q14 14 16.5 6Z");
        canvas.DrawPath(star,paint);
    }));

    public static Bitmap DialogPaper => DialogPaperCache.Value;
    static readonly Lazy<Bitmap> DialogPaperCache = new(() => Surface(960, 800, canvas => {
        canvas.Clear(SKColor.Parse("ead09d"));
        using var file = Asset("Pergament.2.jpg");
        using var paper = SKImage.FromEncodedData(file);
        using var multiply = new SKPaint { BlendMode = SKBlendMode.Multiply };
        canvas.DrawImage(paper, SKRect.Create(960,800), new SKSamplingOptions(SKFilterMode.Linear), multiply);
        foreach (bool vertical in new[] { false, true })
            Fade(canvas, 0, 0, 960, 800, vertical, ["a0845623","00845623","00845623","a0845623"], [0,.04f,.96f,1]);
    }));

    public static readonly Bitmap Raised = KeyFace(false), Pressed = KeyFace(true);

    static Bitmap KeyFace(bool selected) => Surface(600, 168, canvas => {
        canvas.Scale(3);
        using var paint = new SKPaint { IsAntialias = true };
        void Ring(int pad, string color)
        {
            paint.Color = SKColor.Parse(color);
            canvas.DrawRoundRect(SKRect.Create(2 + pad, 2 + pad, 196 - 2*pad, 52 - 2*pad), 26-pad, 26-pad, paint);
        }
        Ring(0, "1e120d");
        using var bevel = SKShader.CreateLinearGradient(new SKPoint(0, 4), new SKPoint(0, 52),
            [SKColor.Parse("fff2c0"), SKColor.Parse("977546"), SKColor.Parse("49321e"),
             SKColor.Parse("c09866"), SKColor.Parse("493421")], [0,.14f,.47f,.86f,1], SKShaderTileMode.Clamp);
        paint.Shader = bevel;
        Ring(2, "ffffff");
        paint.Shader = null;
        Ring(4, "402715");
        Ring(5, "e8c998");
        Ring(6, selected ? "8b382a" : "e2bb7f");
        using var face = new SKRoundRect(SKRect.Create(8,8,184,40),20);
        canvas.Save();
        canvas.ClipRoundRect(face, SKClipOperation.Intersect, true);
        using var paperFile = Asset("Pergament.2.jpg");
        using var paper = SKImage.FromEncodedData(paperFile);
        paint.Color = SKColors.White;
        paint.BlendMode = SKBlendMode.Multiply;
        canvas.DrawImage(paper, SKRect.Create(0,-50,200,150),new SKSamplingOptions(SKFilterMode.Linear),paint);
        paint.BlendMode = SKBlendMode.SrcOver;
        Fade(canvas, 8, 8, 184, 40, true,
            [selected ? "c2310e07" : "be61380b", "75fff5cc","00fff5cc","35512700",selected ? "df310e07" : "d761380b"],
            [0,.15f,.46f,.8f,1]);
        paint.Style = SKPaintStyle.Stroke;
        paint.Color = SKColor.Parse(selected ? "ab310e07" : "8761380b");
        paint.StrokeWidth = 5;
        canvas.DrawRoundRect(face, paint);
        canvas.Restore();
        paint.Style = SKPaintStyle.Fill;
        paint.Color = SKColor.Parse(selected ? "ffda8c" : "735232");
        using var diamonds = SKPath.ParseSvgPathData("M16 25l3 3-3 3-3-3Z M184 25l3 3-3 3-3-3Z");
        canvas.DrawPath(diamonds, paint);
    });
}
