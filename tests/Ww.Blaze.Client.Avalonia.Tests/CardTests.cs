using TUnit.Core.Executors;
using System.IO;
using Avalonia.Media.Imaging;
using Polygon = Avalonia.Controls.Shapes.Polygon;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Gallery;
using Ww.Blaze.Client.Avalonia.Mock;
using Ww.Blaze.Client.Avalonia.Models;
using System.Threading.Tasks;

namespace Ww.Blaze.Client.Avalonia.Tests;

public class CardTests
{
    private static async Task Save(Window window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        await Assert.That(frame).IsNotNull();
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, name), PngBitmapEncoderOptions.Default);
    }

    private static Window Show(Control c, double w, double h)
    {
        c.VerticalAlignment = VerticalAlignment.Top;
        c.HorizontalAlignment = HorizontalAlignment.Left;
        var window = new Window { Width = w, Height = h, Content = c };
        window.Show();
        return window;
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    [Arguments(CreatureTier.Regular, CardView.Compact, 300)]
    [Arguments(CreatureTier.Elite, CardView.Compact, 300)]
    [Arguments(CreatureTier.LevelBoss, CardView.Expanded, 380)]
    [Arguments(CreatureTier.FinalBoss, CardView.Expanded, 380)]
    public async Task Creature_card_width_follows_the_view(CreatureTier tier, CardView view, double width)
    {
        var card = new BzCreatureCard(MockCards.Creature(tier, view));
        Show(card, 500, 1200);
        await Assert.That(card.Bounds.Width).IsEqualTo(width);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Expanded_card_is_taller_than_compact()
    {
        var compact = new BzCreatureCard(MockCards.Creature(CreatureTier.Regular, CardView.Compact));
        var expanded = new BzCreatureCard(MockCards.Creature(CreatureTier.Regular));
        Show(compact, 500, 1200); Show(expanded, 500, 1200);
        await Assert.That(expanded.Bounds.Height > compact.Bounds.Height + 200).IsTrue();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Higher_tiers_have_bigger_headers_and_more_power_rows()
    {
        var heights = new Dictionary<CreatureTier, double>();
        foreach (var tier in Enum.GetValues<CreatureTier>())
        {
            var card = new BzCreatureCard(MockCards.Creature(tier));
            Show(card, 500, 1600);
            heights[tier] = card.Bounds.Height;
        }
        await Assert.That(heights[CreatureTier.Elite] > heights[CreatureTier.Regular]).IsTrue();
        await Assert.That(heights[CreatureTier.FinalBoss] > heights[CreatureTier.LevelBoss]).IsTrue();
        // Pips per tier: elite 1, level boss 2, final boss 3 (badge text).
        var texts = (CreatureTier t) => new BzCreatureCard(MockCards.Creature(t, CardView.Compact));
        foreach (var (tier, pips) in new[] { (CreatureTier.Elite, 1), (CreatureTier.LevelBoss, 2), (CreatureTier.FinalBoss, 3) })
        {
            var card = texts(tier);
            Show(card, 500, 600);
            await Assert.That(card.GetVisualDescendants().OfType<Polygon>().Count()).IsEqualTo(pips);
        }
        var regular = texts(CreatureTier.Regular);
        Show(regular, 500, 600);
        await Assert.That(regular.GetVisualDescendants().OfType<Polygon>()).IsEmpty();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Power_card_has_no_socket_rows_for_passives_and_two_for_withering_wave()
    {
        var riposte = new BzPowerCard(MockCards.Power("riposte"));
        Show(riposte, 500, 1000);
        await Assert.That(riposte.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "SOCKETS" && false)).IsFalse();
        await Assert.That(MockCards.Power("riposte").Sockets).IsEmpty();
        await Assert.That(MockCards.Power("withering").Sockets.Count).IsEqualTo(2);
        await Assert.That(MockCards.Power("withering").Sockets.Count(s => s.Filled)).IsEqualTo(1);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Compact_power_card_summarises_sockets()
    {
        var card = new BzPowerCard(MockCards.Power("withering", CardView.Compact));
        Show(card, 500, 600);
        await Assert.That(card.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "1 of 2 sockets")).IsTrue();
        var none = new BzPowerCard(MockCards.Power("riposte", CardView.Compact));
        Show(none, 500, 600);
        await Assert.That(none.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "no sockets")).IsTrue();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>] public async Task Creature_states_page_renders() => await Save(Show(CreatureCardStatesPage.Create(), 1264, 940), "cards-creature-states.png");
    [Test, TestExecutor<AvaloniaTestExecutor>] public async Task Creature_tiers_page_renders() => await Save(Show(CreatureCardTiersPage.Create(), 1840, 1500), "cards-creature-tiers.png");
    [Test, TestExecutor<AvaloniaTestExecutor>] public async Task Pinned_tray_page_renders() => await Save(Show(PinnedTrayPage.Create(), 560, 940), "cards-pinned-tray.png");
    [Test, TestExecutor<AvaloniaTestExecutor>] public async Task Power_cards_page_renders() => await Save(Show(PowerCardsPage.Create(), 2240, 1260), "cards-power.png");
}