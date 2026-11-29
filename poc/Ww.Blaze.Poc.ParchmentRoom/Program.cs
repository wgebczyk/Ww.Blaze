using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Ww.Blaze.Poc.ParchmentRoom;

/// <summary>Run the window, or `--shot out.png [--tilt 30] [--shadow 55] [--wall 16] [--power] [--hover c,r]` to render one frame headless to a PNG.</summary>
internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        string? Arg(string name) => Array.IndexOf(args, name) is var i and >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        var shot = Arg("--shot");
        if (shot is null)
        {
            AppBuilder.Configure<PocApp>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
            return 0;
        }

        AppBuilder.Configure<PocApp>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
        var screen = new RoomScreen();
        if (Arg("--tilt") is { } t) screen.Map.Tilt = double.Parse(t, System.Globalization.CultureInfo.InvariantCulture);
        if (Arg("--shadow") is { } s) screen.Map.Shadow = double.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
        if (Arg("--wall") is { } w) screen.Map.WallHeight = double.Parse(w, System.Globalization.CultureInfo.InvariantCulture);
        if (args.Contains("--power")) screen.Map.PowerMode = true;
        var window = new Window { Width = RoomScreen.W, Height = RoomScreen.H, Content = screen };
        window.Show();
        if (Arg("--hover") is { } h)
        {
            var p = h.Split(',');
            window.MouseMove(screen.Map.TranslatePoint(screen.Map.GroundToLocal(RoomMap.TileCentre(int.Parse(p[0]), int.Parse(p[1]))), window)!.Value);
        }
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        var frame = window.CaptureRenderedFrame()!;
        frame.Save(shot);
        Console.WriteLine($"{shot}  {frame.PixelSize.Width}x{frame.PixelSize.Height}");
        return 0;
    }
}
