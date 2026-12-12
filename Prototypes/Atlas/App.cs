using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using System.Diagnostics;

namespace WarbandChronicle;

public sealed partial class App : Application
{
    static Preview data = null!;
    static Relief map = null!;
    static string? output;
    internal static readonly System.Diagnostics.Stopwatch Started = new();
    internal static readonly List<string> Stats = [];


    [STAThread]
    public static int Main(string[] args)
    {
        string? Option(string key) => Array.IndexOf(args,key) is int i && i >= 0 && i+1 < args.Length ? args[i+1] : null;
        Started.Start();
        Stats.Add($"Entry working set {System.Diagnostics.Process.GetCurrentProcess().WorkingSet64/1048576d:F1} MiB");
        output = Option("--verify");
        try {
            string? db = Option("--history");
            data = Preview.Load(db,Option("--campaign"),Option("--tip") is string tip ? long.Parse(tip) : null);
            var sw=Stopwatch.StartNew();
            using var relief = new Relief(Option("--terrain"),data.Real.Sheets.FirstOrDefault(s=>s.Locations.Any(Relief.Located)));
            map = relief;
            Stats.Add($"Terrain {sw.Elapsed.TotalMilliseconds:F1} ms");
            var app = AppBuilder.Configure<App>().UseWin32().UseSkia().UseHarfBuzz();
            if (output != null) {
                app.SetupWithoutStarting();
                Prepare();
                Verify.Run(new AtlasView(data.Real, map, example: data.Demo),data,map,Option("--terrain"),output,args.Contains("--capture-steps"));
                return 0;
            }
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

    static void Prepare()
    {
        var first=data.Real.Sheets.LastOrDefault() ?? data.Demo.Sheets.FirstOrDefault();
        if(first==null) return;
        var sw=Stopwatch.StartNew();
        map.Draw(first);
        Stats.Add($"First political view {sw.Elapsed.TotalMilliseconds:F1} ms");
    }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        Resources["RaisedKey"] = new ImageBrush(BookArt.Raised) { Stretch = Stretch.Fill };
        Resources["PressedKey"] = new ImageBrush(BookArt.Pressed) { Stretch = Stretch.Fill };
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) {
            Prepare();
            desktop.MainWindow = new Window {
                Title = "Warband Chronicle · Atlas review", Width = 1360, Height = 800,
                Content = new AtlasView(data.Real, map, example: data.Demo),
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
        }
        base.OnFrameworkInitializationCompleted();
    }
}
