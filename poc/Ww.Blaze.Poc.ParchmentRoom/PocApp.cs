using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Simple;

namespace Ww.Blaze.Poc.ParchmentRoom;

/// <summary>Reuses the shipping client's theme (tokens, fonts, BzButton) so the PoC is judged on the same kit, not a look-alike.</summary>
public sealed class PocApp : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Dark;
        Styles.Add(new SimpleTheme());
        foreach (var f in new[] { "BlazeTheme", "Frame", "Kit" })
            Styles.Add(new StyleInclude(new Uri("avares://Ww.Blaze.Client.Avalonia/")) { Source = new Uri($"avares://Ww.Blaze.Client.Avalonia/Theme/{f}.axaml") });
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime d)
            d.MainWindow = new Window { Title = "Blaze · Try 2 · Room PoC", Width = RoomScreen.W, Height = RoomScreen.H, Content = new RoomScreen() };
        base.OnFrameworkInitializationCompleted();
    }
}
