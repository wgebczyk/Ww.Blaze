using Xunit;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace Ww.Blaze.Client.Avalonia.Tests;

public class MainWindowTests
{
    [AvaloniaFact]
    public void Window_opens_with_an_empty_screen_host()
    {
        var window = new MainWindow();
        window.Show();

        Assert.Null(window.Shell.ScreenHost.Content);
        Assert.Equal(1280, window.MinWidth);
        Assert.Equal("Blaze", window.Title);
    }
}
