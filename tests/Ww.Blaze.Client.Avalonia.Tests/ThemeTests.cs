using TUnit.Core.Executors;
using System.IO;
using Avalonia.Media.Imaging;
using Avalonia.Headless;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Gallery;
using System.Threading.Tasks;

namespace Ww.Blaze.Client.Avalonia.Tests;

public class ThemeTests
{
    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task All_colour_tokens_resolve()
    {
        foreach (var name in TypePage.ColourNames)
            await Assert.That(Application.Current!.FindResource($"Bz{name}Brush")).IsAssignableTo<IBrush>();
        var ember = (SolidColorBrush)Application.Current!.FindResource("BzEmberBrush")!;
        await Assert.That(ember.Color).IsEqualTo(Color.Parse("#a8801f"));
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Embedded_fonts_resolve_to_alegreya()
    {
        var title = (FontFamily)Application.Current!.FindResource("BzTitleFont")!;
        var body = (FontFamily)Application.Current!.FindResource("BzBodyFont")!;
        await Assert.That(FontManager.Current.TryGetGlyphTypeface(new Typeface(title, FontStyle.Normal, FontWeight.Bold), out var t)).IsTrue();
        await Assert.That(t!.FamilyName).Contains("Alegreya SC");
        await Assert.That(FontManager.Current.TryGetGlyphTypeface(new Typeface(body, FontStyle.Italic, FontWeight.Normal), out var b)).IsTrue();
        await Assert.That(b!.FamilyName).Contains("Alegreya");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Type_page_renders_to_png()
    {
        var window = new Window { Width = 900, Height = 700, Content = new TypePage() };
        window.Show();
        var frame = window.CaptureRenderedFrame();
        await Assert.That(frame).IsNotNull();
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, "type-page.png"), PngBitmapEncoderOptions.Default);
    }
}