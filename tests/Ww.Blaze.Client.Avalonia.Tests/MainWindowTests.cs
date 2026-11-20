using Xunit;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace Ww.Blaze.Client.Avalonia.Tests;

public class MainWindowTests
{
    [AvaloniaFact]
    public void Window_opens_with_the_shell_and_the_combat_screen()
    {
        var window = new MainWindow();
        window.Show();

        Assert.IsType<Ww.Blaze.Client.Avalonia.Controls.BzCombatScreen>(window.Shell.ScreenHost.Content);
        Assert.Equal(1280, window.MinWidth);
        Assert.Equal("Blaze", window.Title);
    }
}
