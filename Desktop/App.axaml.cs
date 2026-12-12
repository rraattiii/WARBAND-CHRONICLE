using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace WarbandChronicle;

public sealed partial class App : Application
{
    [STAThread]
    public static void Main(string[] args)
    {
        LocalFiles? files = null;
        try {
            files = new(args is ["--db",var profile,..] ? profile : null);
            AppDomain.CurrentDomain.UnhandledException += (_,e) => files.Log("Unhandled error",e.ExceptionObject as Exception);
        } catch (Exception) { /* A missing log directory must not prevent the window from opening. */ }
        AppBuilder.Configure<App>().UseWin32().UseSkia().UseHarfBuzz().StartWithClassicDesktopLifetime(args);
    }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        Resources["RaisedKey"] = new Avalonia.Media.ImageBrush(BookArt.Raised) { Stretch = Avalonia.Media.Stretch.Fill };
        Resources["PressedKey"] = new Avalonia.Media.ImageBrush(BookArt.Pressed) { Stretch = Avalonia.Media.Stretch.Fill };
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) {
            var args = desktop.Args ?? [];
            desktop.MainWindow = args switch {
                [] => new JournalWindow(null),
                ["--db", var profile] => new JournalWindow(profile),
                ["--db", var profile, "--settlements"] => new JournalWindow(profile, true),
                ["--db", var profile, "--atlas"] => new JournalWindow(profile, openAtlas: true),
                ["--atlas"] => new JournalWindow(null, openAtlas: true),
                ["--settlements"] => new JournalWindow(null, true),
                _ => new Avalonia.Controls.Window {
                    Title = "Warband Chronicle", Width = 420, Height = 100,
                    Content = new Avalonia.Controls.TextBlock {
                        Text = "Usage: WarbandChronicle.exe [--db PROFILE] [--settlements | --atlas]", Margin = new Thickness(20)
                    }
                }
            };
        }
        base.OnFrameworkInitializationCompleted();
    }
}
