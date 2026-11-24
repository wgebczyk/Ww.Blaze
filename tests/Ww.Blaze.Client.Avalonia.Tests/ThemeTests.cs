using Avalonia.Media.Imaging;
using Avalonia.Headless;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Gallery;
using Xunit;

namespace Ww.Blaze.Client.Avalonia.Tests;

public class ThemeTests
{
    [AvaloniaFact]
    public void All_colour_tokens_resolve()
    {
        foreach (var name in TypePage.ColourNames)
            Assert.IsAssignableFrom<IBrush>(Application.Current!.FindResource($"Bz{name}Brush"));
        var ember = (SolidColorBrush)Application.Current!.FindResource("BzEmberBrush")!;
        Assert.Equal(Color.Parse("#a8801f"), ember.Color);
    }

    [AvaloniaFact]
    public void Embedded_fonts_resolve_to_alegreya()
    {
        var title = (FontFamily)Application.Current!.FindResource("BzTitleFont")!;
        var body = (FontFamily)Application.Current!.FindResource("BzBodyFont")!;
        Assert.True(FontManager.Current.TryGetGlyphTypeface(new Typeface(title, FontStyle.Normal, FontWeight.Bold), out var t));
        Assert.Contains("Alegreya SC", t!.FamilyName);
        Assert.True(FontManager.Current.TryGetGlyphTypeface(new Typeface(body, FontStyle.Italic, FontWeight.Normal), out var b));
        Assert.Contains("Alegreya", b!.FamilyName);
    }

    [AvaloniaFact]
    public void Type_page_renders_to_png()
    {
        var window = new Window { Width = 900, Height = 700, Content = new TypePage() };
        window.Show();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, "type-page.png"), PngBitmapEncoderOptions.Default);
    }
}
