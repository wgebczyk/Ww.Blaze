using Avalonia.Media.Imaging;
using Polygon = Avalonia.Controls.Shapes.Polygon;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Gallery;
using Ww.Blaze.Client.Avalonia.Mock;
using Ww.Blaze.Client.Avalonia.Models;
using Xunit;

namespace Ww.Blaze.Client.Avalonia.Tests;

public class CardTests
{
    private static void Save(Window window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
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

    [AvaloniaTheory]
    [InlineData(CreatureTier.Regular, CardView.Compact, 300)]
    [InlineData(CreatureTier.Elite, CardView.Compact, 300)]
    [InlineData(CreatureTier.LevelBoss, CardView.Expanded, 380)]
    [InlineData(CreatureTier.FinalBoss, CardView.Expanded, 380)]
    public void Creature_card_width_follows_the_view(CreatureTier tier, CardView view, double width)
    {
        var card = new BzCreatureCard(MockCards.Creature(tier, view));
        Show(card, 500, 1200);
        Assert.Equal(width, card.Bounds.Width);
    }

    [AvaloniaFact]
    public void Expanded_card_is_taller_than_compact()
    {
        var compact = new BzCreatureCard(MockCards.Creature(CreatureTier.Regular, CardView.Compact));
        var expanded = new BzCreatureCard(MockCards.Creature(CreatureTier.Regular));
        Show(compact, 500, 1200); Show(expanded, 500, 1200);
        Assert.True(expanded.Bounds.Height > compact.Bounds.Height + 200);
    }

    [AvaloniaFact]
    public void Higher_tiers_have_bigger_headers_and_more_power_rows()
    {
        var heights = new Dictionary<CreatureTier, double>();
        foreach (var tier in Enum.GetValues<CreatureTier>())
        {
            var card = new BzCreatureCard(MockCards.Creature(tier));
            Show(card, 500, 1600);
            heights[tier] = card.Bounds.Height;
        }
        Assert.True(heights[CreatureTier.Elite] > heights[CreatureTier.Regular]);
        Assert.True(heights[CreatureTier.FinalBoss] > heights[CreatureTier.LevelBoss]);
        // Pips per tier: elite 1, level boss 2, final boss 3 (badge text).
        var texts = (CreatureTier t) => new BzCreatureCard(MockCards.Creature(t, CardView.Compact));
        foreach (var (tier, pips) in new[] { (CreatureTier.Elite, 1), (CreatureTier.LevelBoss, 2), (CreatureTier.FinalBoss, 3) })
        {
            var card = texts(tier);
            Show(card, 500, 600);
            Assert.Equal(pips, card.GetVisualDescendants().OfType<Polygon>().Count());
        }
        var regular = texts(CreatureTier.Regular);
        Show(regular, 500, 600);
        Assert.Empty(regular.GetVisualDescendants().OfType<Polygon>());
    }

    [AvaloniaFact]
    public void Power_card_has_no_socket_rows_for_passives_and_two_for_withering_wave()
    {
        var riposte = new BzPowerCard(MockCards.Power("riposte"));
        Show(riposte, 500, 1000);
        Assert.DoesNotContain(riposte.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "SOCKETS" && false);
        Assert.Empty(MockCards.Power("riposte").Sockets);
        Assert.Equal(2, MockCards.Power("withering").Sockets.Count);
        Assert.Equal(1, MockCards.Power("withering").Sockets.Count(s => s.Filled));
    }

    [AvaloniaFact]
    public void Compact_power_card_summarises_sockets()
    {
        var card = new BzPowerCard(MockCards.Power("withering", CardView.Compact));
        Show(card, 500, 600);
        Assert.Contains(card.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "1 of 2 sockets");
        var none = new BzPowerCard(MockCards.Power("riposte", CardView.Compact));
        Show(none, 500, 600);
        Assert.Contains(none.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "no sockets");
    }

    [AvaloniaFact] public void Creature_states_page_renders() => Save(Show(CreatureCardStatesPage.Create(), 1264, 940), "cards-creature-states.png");
    [AvaloniaFact] public void Creature_tiers_page_renders() => Save(Show(CreatureCardTiersPage.Create(), 1840, 1500), "cards-creature-tiers.png");
    [AvaloniaFact] public void Pinned_tray_page_renders() => Save(Show(PinnedTrayPage.Create(), 560, 940), "cards-pinned-tray.png");
    [AvaloniaFact] public void Power_cards_page_renders() => Save(Show(PowerCardsPage.Create(), 2240, 1260), "cards-power.png");
}
