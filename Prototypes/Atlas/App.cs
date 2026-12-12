using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace WarbandChronicle;

public sealed partial class App : Application
{
    static Preview data = null!;
    static Dictionary<Sheet,Bitmap> images = [];
    static string? output;
    static bool terrain;
    static Action fill = null!;

    [STAThread]
    public static int Main(string[] args)
    {
        string? Option(string key) => Array.IndexOf(args,key) is int i && i >= 0 && i+1 < args.Length ? args[i+1] : null;
        output = Option("--verify");
        try {
            string db = Option("--history") ?? throw new ArgumentException("Supply a Chronicle history file with --history.");
            data = Preview.Load(db,Option("--campaign"),Option("--tip") is string tip ? long.Parse(tip) : null);
            var relief = new Relief(Option("--terrain"),data.Real.Sheets[0]);
            terrain = relief.HasTerrain;
            var app = AppBuilder.Configure<App>().UseWin32().UseSkia().UseHarfBuzz();
            void Maps()
            {
                var cache = new Dictionary<string,Bitmap>();
                foreach (var sheet in data.Real.Sheets.Concat(data.Demo.Sheets)) {
                    var key = string.Join(",",sheet.Locations.Select(s=>$"{s.Code}/{s.FactionId}/{s.X}/{s.Y}")) +
                        string.Join(",",sheet.Kingdoms.Select(k=>$"{k.Id}/{k.Colour}"));
                    if (!cache.TryGetValue(key,out var image))
                        cache.Add(key,image = relief.Draw(sheet));
                    images.Add(sheet,image);
                }
            }
            if (output != null) {
                app.SetupWithoutStarting();
                Maps();
                Verify.Run(new AtlasWindow(data,images,terrain),data,output);
                return 0;
            }
            fill = Maps;
            app.StartWithClassicDesktopLifetime(args);
            return 0;
        } catch (Exception error) {
            if (output != null) {
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output,"error.txt"),error.ToString());
            } else ShowError(error.Message);
            return 1;
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern int MessageBoxW(nint owner, string message, string caption, int flags);
    static void ShowError(string message) => MessageBoxW(0,message,"Warband Chronicle · Atlas preview",16);

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        Resources["RaisedKey"] = new ImageBrush(BookArt.Raised) { Stretch = Stretch.Fill };
        Resources["PressedKey"] = new ImageBrush(BookArt.Pressed) { Stretch = Stretch.Fill };
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) {
            fill();
            desktop.MainWindow = new AtlasWindow(data,images,terrain);
        }
        base.OnFrameworkInitializationCompleted();
    }
}
