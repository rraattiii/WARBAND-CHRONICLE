using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using static WarbandChronicle.Ink;
using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

static class Dialogs
{
    // At high Windows scaling the usable area can be narrower than one row of
    // actions. Keep scrollable content and pinned actions in the same coordinate system.
    internal static void FitWindow(Window window,double minWidth,double minHeight)
    {
        window.MinWidth=420;
        window.MinHeight=220;
        if(window.Content is not Control content)return;
        window.Content=null;
        window.Content=new SmallWindow(minWidth,minHeight){Child=content};
    }

    sealed class SmallWindow(double minWidth,double minHeight):Decorator
    {
        double Scale(Size size)=>Math.Min(1,Math.Min(size.Width/minWidth,size.Height/minHeight));
        protected override Size MeasureOverride(Size available)
        {
            var factor=Scale(available);
            if(Child==null || factor<=0)return default;
            Child.Measure(new Size(available.Width/factor,available.Height/factor));
            return new Size(Child.DesiredSize.Width*factor,Child.DesiredSize.Height*factor);
        }
        protected override Size ArrangeOverride(Size finalSize)
        {
            var factor=Scale(finalSize);
            if(Child!=null && factor>0){
                Child.RenderTransformOrigin=RelativePoint.TopLeft;
                Child.RenderTransform=factor<1?new ScaleTransform(factor,factor):null;
                Child.Arrange(new Rect(0,0,finalSize.Width/factor,finalSize.Height/factor));
            }
            return finalSize;
        }
    }

    public static void Setup(Window window, string title, Control content, double height, Control? footer = null)
    {
        window.Title = "Warband Chronicle";
        window.Width = 620;
        window.Height = height;
        window.MinWidth = 605;
        window.MinHeight = 200;
        window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        window.Opened += (_, _) => {
            if (window.Screens.ScreenFromWindow(window) is not { } screen) return;
            window.MaxHeight = Math.Max(200,screen.WorkingArea.Height / screen.Scaling - 52);
            window.MaxWidth = Math.Max(420,screen.WorkingArea.Width / screen.Scaling - 28);
            window.MinWidth=Math.Min(window.MinWidth,window.MaxWidth);
        };
        window.Background = Brush.Parse("#4E2216");
        window.FontFamily = Book;
        var panel = Ink.Grid(rows: "Auto,*");
        panel.Margin = new Thickness(28, 20);
        var heading = Text(title, 30, Wine, true);
        heading.Margin = new Thickness(0, 0, 0, 12);
        panel.Place(heading);
        if(footer!=null) {
            panel.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            footer.Margin=new Thickness(0,10,0,0);
            panel.Place(footer,row:2);
        } else if (content is StackPanel list && list.Children.LastOrDefault() is StackPanel { Orientation: Orientation.Horizontal } actions) {
            list.Children.Remove(actions);
            panel.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            actions.Margin = new Thickness(0,10,0,0);
            panel.Place(actions,row:2);
        }
        content.Margin = new Thickness(0,0,18,0);
        panel.Place(Scroll(content), row: 1);
        window.Content = new Border {
            BorderBrush = Brush.Parse("#9B7A4F"), BorderThickness = new Thickness(4), Padding = new Thickness(2),
            Child = new Border {
                BorderBrush = Brush.Parse("#D3B37F"), BorderThickness = new Thickness(2),
                Background = new ImageBrush(BookArt.DialogPaper) { Stretch = Stretch.Fill }, Child = panel
            }
        };
        FitWindow(window,605,Math.Min(height,365));
        window.KeyDown += (_, e) => {
            if(e.Handled)return;
            if(e.Key==Avalonia.Input.Key.F1 && window is not Guide){
                e.Handled=true;
                Guide.Open(window);
            }
            if(e.Key==Avalonia.Input.Key.Escape){e.Handled=true;window.Close();}
        };
    }

    public static StackPanel Actions(params Control[] controls)
    {
        var row=new StackPanel {Orientation=Orientation.Horizontal,Spacing=10};
        foreach(var control in controls)row.Children.Add(control);
        return row;
    }

    public static Button ActionButton(string label, Action action)
    {
        var button = MetalKey(label, action, 18);
        button.Width = Math.Clamp(48 + label.Length * 10, 162, 332);
        return button;
    }

    public static Button Primary(string label,Action action)
    {
        var button=ActionButton(label,action);
        button.Classes.Add("selected");
        return button;
    }

    public static Task Message(Window owner, string title, string message)
    {
        var window = new Window();
        var items = new StackPanel { Spacing = 12 };
        items.Children.Add(Text(message, 19));
        Setup(window, title, items, Math.Clamp(224 + message.Length / 52 * 28,240,450), ActionButton("Close", () => window.Close()));
        return window.ShowDialog(owner);
    }

    public static Window Choose<T>(string title, IEnumerable<T> options, Func<T, string> name,
        Func<T, Button?>? customLink = null) where T : class
    {
        var window = new Window();
        var items = new StackPanel();
        foreach (var option in options) {
            string label = name(option);
            var b = customLink?.Invoke(option) ?? Link(Text(label, 19, Blue, true), label, () => window.Close(option));
            b.Classes.Add("choice");
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.Padding = new Thickness(4, 12);
            items.Children.Add(Rule());
            items.Children.Add(b);
        }
        items.Children.Add(DoubleRule());
        var cancel = ActionButton("Cancel", () => window.Close());
        cancel.Margin = new Thickness(0, 14, 0, 0);
        Setup(window, title, items, Math.Clamp(168 + items.Children.Count * 29, 270, 540), cancel);
        return window;
    }

    public static async Task<CampaignInfo?> SelectCampaign(Window owner,List<CampaignInfo> options,string? profile)
    {
        var descriptions=await Task.Run(()=>{
            using var store=new HistoryStore(profile);
            return options.ToDictionary(c=>c.Id,c=>{
                var rows=store.Snapshots(c.Campaign);
                var latest=rows.MaxBy(r=>r.GameTicks);
                return latest==null?c.Campaign:
                    $"{c.Campaign}   ·   {Count(CampaignHistory.Tips(rows).Count(),"timeline")}\n{Entry.Choice(latest)}";
            });
        });
        return await Choose("Choose a campaign",options,c=>descriptions[c.Id]).ShowDialog<CampaignInfo?>(owner);
    }

    public static Task<SnapshotInfo?> SelectTip(Window owner, SnapshotInfo[] tips) =>
        Choose("Choose a timeline", tips, s=>$"Timeline {Array.IndexOf(tips,s)+1}   ·   {Entry.Choice(s)}").ShowDialog<SnapshotInfo?>(owner);

    public static Task<SnapshotInfo?> SelectParent(Window owner, List<SnapshotInfo> rows) =>
        Choose("Choose the previous save", rows.AsEnumerable().Reverse(), s=>$"Entry {rows.IndexOf(s)+1}   ·   {Entry.Choice(s)}").ShowDialog<SnapshotInfo?>(owner);

    public static async Task Credits(Window owner)
    {
        var dialog=await CreditsPage();
        if(owner.IsVisible)await dialog.ShowDialog(owner);
    }

    internal static async Task<Window> CreditsPage()
    {
        var window = new Window();
        var body = new StackPanel { Spacing = 12 };
        body.Children.Add(Text("Warband Chronicle is an unofficial companion for offline use. Any custom title art belongs to its owners.", 19));
        string? version = System.Reflection.CustomAttributeExtensions.GetCustomAttribute<
            System.Reflection.AssemblyInformationalVersionAttribute>(typeof(App).Assembly)?.InformationalVersion.Split('+')[0];
        body.Children.Add(Text("Strelok  ·  Version " + version,18,Wine,true));
        body.Children.Add(Text("Project and issue tracker",19,Blue,true));
        body.Children.Add(new SelectableTextBlock { Text = "https://github.com/rraattiii/WARBAND-CHRONICLE", FontSize = 17 });
        body.Children.Add(Text("I make free tools for people who still enjoy older games. If you enjoy Warband Chronicle and would like to support my future projects, you can find me on Patreon. Everything I make will remain free.",18));
        body.Children.Add(CreatorSupport.Link());
        body.Children.Add(Rule());
        body.Children.Add(Text("Copyright © 2026 Warband Chronicle contributors. You may share and modify the program under the GNU GPL version 3 only. It comes without warranty. See LICENSE.txt for the terms and SOURCE.md for the source code.",18));
        foreach (var file in new[] { "SOURCES.md", "OFL.txt" }) {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", file);
            string credit = File.Exists(path) ? await File.ReadAllTextAsync(path) : $"{file} is missing.";
            body.Children.Add(Text(credit.Replace("## ", "").Replace("# ", ""), 18));
        }
        body.Children.Add(Text("The portable ZIP includes third-party notices in the Licenses folder.",18));
        Setup(window, "Sources & credits", body, 598,ActionButton("Close",()=>window.Close()));
        return window;
    }
}
