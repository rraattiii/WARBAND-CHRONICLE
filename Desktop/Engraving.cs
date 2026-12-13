using System.Globalization;
using System.Xml.Linq;
using Avalonia.Platform;
using SkiaSharp;
using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

// All surfaces, typefaces and relief data belong to one export operation.
sealed partial class CampaignPrint(Account account, string? terrain, CancellationToken stop) : IDisposable
{
    static readonly SKColor Brown=new(61,35,23), Wine=new(122,34,27), Gold=new(159,105,39),
        Night=new(35,62,66), Vellum=new(249,230,188);
    static Stream Asset(string name)=>AssetLoader.Open(new Uri("avares://WarbandChronicle/Assets/"+name));
    readonly SKTypeface face=LoadFace();
    readonly SKTypeface georgian=SKTypeface.FromFamilyName("Sylfaen");
    readonly SKPaint pen=new(){ IsAntialias=true };
    readonly SKSamplingOptions sample=new(SKFilterMode.Linear);
    SKBitmap? ground;
    Relief? relief;
    SKCanvas c=null!;
    static SKTypeface LoadFace()
    {
        using var font=Asset("Chronicle-Semibold.ttf");
        return SKTypeface.FromStream(font);
    }
    public void Dispose()
    {
        relief?.Dispose();
        ground?.Dispose();
        pen.Dispose();
        face.Dispose();
        georgian.Dispose();
    }
    static byte[] Encode(SKBitmap surface,SKEncodedImageFormat format=SKEncodedImageFormat.Png)
    {
        using var data=surface.Encode(format,94);
        return data.ToArray();
    }
    SKPaint Style(SKColor col,float width=0) {
        pen.Color=col;
        pen.Style=width==0 ? SKPaintStyle.Fill : SKPaintStyle.Stroke;
        pen.StrokeWidth=width;
        return pen;
    }
    void Line(float x,float y,float x2,float y2,SKColor col,float w=1.6f)=>c.DrawLine(x,y,x2,y2,Style(col,w));
    void Diamond(float x,float y,float r,SKColor col)
    {
        c.Save();c.Translate(x,y);c.RotateDegrees(45);c.DrawRect(-r*.7f,-r*.7f,1.4f*r,1.4f*r,Style(col));c.Restore();
    }
    void Rule(float l,float r,float y)
    {
        float mid=(l+r)/2;
        Line(l,y,mid-18,y,Gold);Line(mid+18,y,r,y,Gold);
        Diamond(mid,y,10,Wine);Diamond(mid,y,4,Vellum);
        Diamond(mid-17,y,4,Gold);Diamond(mid+17,y,4,Gold);
    }
    SKFont Font(string value,float size) => new(value.Any(ch=>ch is >= '\u10a0' and <= '\u10ff' or >= '\u1c90' and <= '\u1cbf')?georgian:face,size) {
        Edging=SKFontEdging.Antialias, Subpixel=true };
    void Label(string text,float x,float baseline,float size,float width,SKColor ink,
        SKTextAlign align=SKTextAlign.Center,bool halo=false)
    {
        if(text.Length==0 || width<=0)return;
        text=text.ReplaceLineEndings(" ");
        using var font=Font(text,size);
        float length=font.MeasureText(text);
        if(length>width)font.Size=Math.Max(size*.73f,size*width/length);
        if(font.MeasureText(text)>width){
            var pos=StringInfo.ParseCombiningCharacters(text);
            int a=0,b=pos.Length;
            while(a+1<b) {
                int k=(a+b)/2;
                if(font.MeasureText(text[..pos[k]]+"…")<=width)a=k;else b=k;
            }
            text=text[..pos[a]]+"…";
        }
        if(halo)c.DrawText(text,x,baseline,align,font,Style(Vellum,4));
        c.DrawText(text,x,baseline,align,font,Style(ink));
    }
    void Shield(float x,float y,float h)
    {
        using var file=Asset("crest.svg");
        c.Save();c.Translate(x-h*21/52,y-h/2);c.Scale(h/52);
        foreach(var p in XDocument.Load(file).Root!.Elements()) {
            using var path=SKPath.ParseSvgPathData(p.Attribute("d")!.Value);
            c.DrawPath(path,Style(SKColor.Parse(p.Attribute("fill")!.Value)));
            if(p.Attribute("stroke") is {} stroke)c.DrawPath(path,Style(SKColor.Parse(stroke.Value),2));
        }
        c.Restore();
    }
    void Flourish(float x,float y,float size)
    {
        c.Save();c.Translate(x,y);c.Scale(size);
        for(int side=0;side<2;side++) {
            using var vine=SKPath.ParseSvgPathData("M8 0 C38 -2 58 -38 84 -15 C99 -1 76 13 70 1 C67 -7 78 -10 79 -5 M41 -12 Q64 -25 100 -12 Q113 -8 125 -15 M18 -3 Q46 14 65 2");
            c.DrawPath(vine,Style(Gold,2));
            using var leaves=SKPath.ParseSvgPathData("M14 -2 Q24 -21 39 -19 Q34 -6 14 -2 M33 3 Q55 2 58 15 Q45 16 33 3 M91 -13 Q104 -30 115 -24 Q109 -12 91 -13");
            c.DrawPath(leaves,Style(Night));c.DrawPath(leaves,Style(Gold,1));
            c.DrawCircle(77,-4,4,Style(Wine));Diamond(126,-15,4,Wine);
            c.Scale(-1,1);
        }
        Diamond(0,0,7,Wine);
        c.Restore();
    }
    void Paper(float width,float height)
    {
        c.Clear(Vellum);
        using var stream=Asset("Pergament.2.jpg");
        using var image=SKImage.FromEncodedData(stream);
        using var paint=new SKPaint{ BlendMode=SKBlendMode.Multiply, Color=SKColors.White.WithAlpha(203) };
        c.DrawImage(image,SKRect.Create(width,height),sample,paint);
        using var shade=SKShader.CreateRadialGradient(new(width/2,height/2),MathF.Sqrt(width*width+height*height)/2,
            [SKColors.Transparent,SKColors.Transparent,new SKColor(110,56,12,74)],[0,.65f,1],SKShaderTileMode.Clamp);
        using var wash=new SKPaint {Shader=shade};
        c.DrawPaint(wash);
        foreach(var (d,thick,col) in new[]{(10,3,Brown),(17,6,Wine),(24,2,Gold),(32,1.3f,Brown)})
            c.DrawRect(d,d,width-2*d,height-2*d,Style(col,thick));
        foreach(int dx in new[]{1,-1})foreach(int dy in new[]{1,-1}){
            c.Save();c.Translate(dx>0?0:width,dy>0?0:height);c.Scale(dx,dy);
            using var path=SKPath.ParseSvgPathData("M15 15 H129 V26 Q83 26 67 44 L44 67 Q26 83 26 129 H15 Z");
            c.DrawPath(path,Style(Night));c.DrawPath(path,Style(Gold,2));
            for(int n=0;n<2;n++){
                for(int k=0;k<5;k++)Diamond(54+14*k,21,3,Vellum);
                c.RotateDegrees(90);c.Scale(1,-1);
            }
            c.DrawCircle(35,35,18,Style(Wine));c.DrawCircle(35,35,18,Style(Gold,3));
            c.Translate(35,35);
            for(int j=0;j<8;j++){c.RotateDegrees(45);c.DrawOval(0,-8,2.6f,5.5f,Style(Vellum));}
            c.Restore();
        }
    }
    void Compass(float x,float y,float radius)
    {
        c.Save();c.Translate(x,y);c.Scale(radius/60);
        foreach(float r in new[]{33,40,44})c.DrawCircle(0,0,r,Style(Brown.WithAlpha(166),1.4f));
        for(int n=0;n<32;n++){
            c.RotateDegrees(11.25f);Line(0,-41,0,-44,Brown,1);
            if(n%4!=0)continue;
            using var point=SKPath.ParseSvgPathData(n%8==0?"M0 -58 L8 0 H-8 Z":"M0 -35 L5 0 H-5 Z");
            c.DrawPath(point,Style(Vellum));c.DrawPath(point,Style(Brown,1));
            using var half=SKPath.ParseSvgPathData(n%8==0?"M0 -57 L8 0 H0 Z":"M0 -34 L5 0 H0 Z");
            c.DrawPath(half,Style(n%8==0?Wine:Night));
        }
        c.DrawCircle(0,0,8,Style(Gold));c.DrawCircle(0,0,4,Style(Brown));
        Label("N",0,-61,21,28,Brown);c.Restore();
    }

    public bool Terrain => relief?.HasTerrain==true;
    public string MapNote => !Terrain ? "Schematic · recorded positions"+(account.Show.Kingdoms?" · borders estimated":"") :
        account.Show.Kingdoms ? "Territorial borders are estimated" : "Geographical view";
    void Map(Sheet sheet,SKRect box,bool compact=false)
    {
        stop.ThrowIfCancellationRequested();
        relief??=new Relief(account.Fiction?null:terrain,sheet);
        ground??=new SKBitmap(Relief.Width,Relief.Height,SKColorType.Bgra8888,SKAlphaType.Opaque);
        bool political=account.Show.Kingdoms;
        relief.PaintPlate(ground,sheet,political);
        stop.ThrowIfCancellationRequested();
        var colours=Relief.Palette(sheet.Kingdoms);
        c.Save();c.ClipRect(box);
        c.Translate(box.Left,box.Top);
        float scale=box.Width/1600, h=box.Height/scale;
        c.Scale(scale);
        // Use the same world frame for both ends, including when one kingdom controls all sites.
        float y0=(Relief.Height-h)/2;
        c.Translate(0,-y0);
        using var groundImage=SKImage.FromBitmap(ground);
        c.DrawImage(groundImage,SKRect.Create(1600,1184),sample);
        for(int x=100;x<1600;x+=100)Line(x,0,x,1184,Brown.WithAlpha(23),1);
        for(int y=100;y<1184;y+=100)Line(0,y,1600,y,Brown.WithAlpha(23),1);
        Compass(108,y0+125,74);
        var sites=sheet.Locations.Where(Relief.Located).Where(p=>account.Fiction || p.Kind=="Town" || (p.Lord==0 && account.Show.Holdings))
            .OrderByDescending(p=>account.Show.Holdings && p.Lord==0).ThenBy(p=>p.Code,StringComparer.Ordinal)
            .Select(p=>(site:p,at:Relief.PointOf(p))).ToArray();
        List<SKRect> busy=[new(14,y0+14,188,y0+212)];
        foreach(var (site,at) in sites){
            float x=(float)at.X,y=(float)at.Y;
            bool personal=site.Lord==0 && account.Show.Holdings;
            if(personal){c.DrawCircle(x,y,22,Style(Vellum,7));c.DrawCircle(x,y,22,Style(Wine,4));}
            if(site.Kind=="Town"){
                c.DrawCircle(x,y,14,Style(Vellum));
                c.DrawCircle(x,y,14,Style(Brown,2.5f));
                var color=political ? colours.GetValueOrDefault(site.FactionId??-1,Brown) : Night;
                c.Save();c.Translate(x,y);
                using var tower=SKPath.ParseSvgPathData("M-9 -8 h4 v4 h3 v-4 h4 v4 h3 v-4 h4 v9 h-2 v7 h-5 v-5 h-4 v5 h-5 v-7 h-2 Z");
                c.DrawPath(tower,Style(color));c.DrawPath(tower,Style(Brown,1.4f));c.Restore();
            } else if(account.Fiction && site.Kind=="Village"){
                c.DrawCircle(x,y,5,Style(Brown));c.DrawCircle(x,y,3,Style(Vellum));
            } else Diamond(x,y,9,Wine);
            busy.Add(new(x-18,y-18,x+18,y+18));
        }
        foreach(var (site,at) in sites.Where(p=>p.site.Kind=="Town" || account.Fiction)){
            var name=account.Safe(site.Name);
            float x=(float)at.X,y=(float)at.Y,size=site.Kind!="Town"?25:compact?40:33;
            using var font=Font(name,size);
            float w=Math.Min(font.MeasureText(name)+13,245),height=size+9;
            foreach(var (xx,yy) in new[]{(x,y-45),(x,y+45),(x+27+w/2,y),(x-27-w/2,y),(x+20,y+54),(x-20,y-54)}) {
                SKRect rect=new(xx-w/2,yy-height/2,xx+w/2,yy+height/2);
                if(rect.Left<10 || rect.Right>1590 || rect.Top<y0+8 || rect.Bottom>y0+h-8 || busy.Any(r=>r.IntersectsWith(rect)))continue;
                busy.Add(rect);
                Label(name,xx,yy+size*.31f,size,w-12,Brown,halo:true);
                break;
            }
        }
        c.Restore();
        c.DrawRect(box,Style(Brown,3));
        box.Inflate(5,5);c.DrawRect(box,Style(Gold,2));
        foreach(float x in new[]{box.Left,box.Right})foreach(float y in new[]{box.Top,box.Bottom})Diamond(x,y,7,Wine);
    }

    public byte[] Illustration(Sheet sheet)
    {
        using var bitmap=new SKBitmap(1620,1204);
        using var canvas=new SKCanvas(bitmap);
        c=canvas;c.Clear(Vellum);
        Map(sheet,SKRect.Create(10,10,1600,1184));
        return Encode(bitmap,SKEncodedImageFormat.Jpeg);
    }
}
