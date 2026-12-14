using Avalonia.Automation;
using Avalonia.Controls;
using static WarbandChronicle.Ink;

namespace WarbandChronicle;

static class CreatorSupport
{
    public const string Label = "Support on Patreon";
    static readonly Uri Page = new("https://www.patreon.com/Strelok933");

    // Only an explicit activation hands this fixed URL to the user's browser.
    public static Button Link(bool welcome = false, Func<Uri, Task<bool>>? launch = null)
    {
        var label = welcome ? "Support my work" : Label;
        var caption = Text(label, 19, welcome ? Gold : Blue, true);
        var button = new Button { Content = caption, Classes = { "ink" } };
        AutomationProperties.SetName(button, label);
        AutomationProperties.SetHelpText(button, "Opens Patreon in your browser");
        button.Click += async (_, _) => {
            if (!button.IsEnabled) return;
            button.IsEnabled = false;
            bool opened = false;
            try {
                var owner = TopLevel.GetTopLevel(button);
                if (launch != null) opened = await launch(Page);
                else if (owner != null) opened = await owner.Launcher.LaunchUriAsync(Page);
            } catch (Exception) {
                // A missing or unavailable browser does not need an error dialog.
            } finally {
                button.IsEnabled = true;
            }
            caption.Text = opened ? label : Page.AbsoluteUri;
            AutomationProperties.SetName(button, opened ? label : $"Couldn’t open {Page}. Try again");
        };
        return button;
    }
}
