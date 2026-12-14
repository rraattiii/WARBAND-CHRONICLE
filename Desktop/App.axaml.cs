using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace WarbandChronicle;

public sealed partial class App : Application
{
    static EventWaitHandle? reactivate;

    [STAThread]
    public static void Main(string[] args)
    {
        // One desktop lifetime per Windows session and journal. An additional launch
        // signals the existing book, including when it is hidden in the notification area.
        string key=args is ["--db",var id,..]?"profile-"+id.ToUpperInvariant():"default";
        if(key.Length>72 || key.Any(c=>!char.IsAsciiLetterOrDigit(c) && c!='-' && c!='_'))return;
        using var wake=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\WarbandChronicle-"+key,out bool primary);
        if(!primary){wake.Set();return;}
        reactivate=wake;
        LocalFiles? files = null;
        string? marker=null;
        try {
            files = new(args is ["--db",var profile,..] ? profile : null);
            string? version=typeof(App).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute),false)
                .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion;
            files.Log($"Session {Environment.ProcessId} opened {version}");
            AppDomain.CurrentDomain.ProcessExit+=(_,_)=>files.Log($"Session {Environment.ProcessId} process exit {Environment.ExitCode}");
            TaskScheduler.UnobservedTaskException+=(_,e)=>files.Log("Unobserved task",e.Exception.GetBaseException());
            Avalonia.Threading.Dispatcher.UIThread.UnhandledException+=(_,e)=>files.Log("UI exception",e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (_,e) => files.Log("Unhandled error",e.ExceptionObject as Exception);
            marker=Path.Join(files.Home,"Active-session.json");
            if(File.Exists(marker))files.Log("Previous session has no completion marker. Cause unknown.");
            LocalFiles.Write(marker,Environment.ProcessId);
        } catch (Exception) { /* A missing log directory must not prevent the window from opening. */ }
        AppBuilder.Configure<App>().UseWin32().UseSkia().UseHarfBuzz().StartWithClassicDesktopLifetime(args);
        files?.Log("Desktop lifetime ended normally");
        try {if(marker!=null)File.Delete(marker);}
        catch(Exception e){files?.Log("Session marker",e);}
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
            BookArt.PreparePaper();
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
            if(reactivate!=null && desktop.MainWindow is JournalWindow main) {
                var wait=ThreadPool.RegisterWaitForSingleObject(reactivate,(_,_)=>
                    Avalonia.Threading.Dispatcher.UIThread.Post(main.Reactivate),null,Timeout.Infinite,false);
                desktop.Exit+=(_,_)=>wait.Unregister(null);
            }
        }
        base.OnFrameworkInitializationCompleted();
    }
}
