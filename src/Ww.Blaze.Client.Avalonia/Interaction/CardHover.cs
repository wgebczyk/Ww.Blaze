using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Interaction;

/// <summary>
/// A card that follows the hover pattern (plan M1.10, wired for live fights): the pointer rests on something for 0.15 s and its card shows compact, a hold of 2.5 s more grows it into the expanded card,
/// leaving takes it away. The thing hovered is a key (a creature's id, a power slot); <paramref name="build"/> makes the card for a key and a view, or null for none. The card is drawn in the overlay layer
/// beside the hovered area and never takes the pointer. The timing is the shared <see cref="HoverStateMachine"/>.
/// </summary>
public sealed class CardHover : IDisposable
{
    private readonly Func<int, CardView, double, Control?> _build;
    private readonly HoverStateMachine _sm = new(true);
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly System.Diagnostics.Stopwatch _clock = new();
    private int? _key;
    private Visual? _host;
    private Rect _area;
    private Control? _card;
    private (int Key, CardView View)? _shown;
    private OverlayLayer? _layer;

    /// <param name="build">The card for a key, a view and how far the hold has gone (0 to 1, for the "hold to expand" line).</param>
    public CardHover(Func<int, CardView, double, Control?> build)
    {
        _build = build;
        _timer.Tick += (_, _) => Tick();
    }

    /// <summary>The card on screen, for tests.</summary>
    public Control? Card => _card;

    public int? Key => _key;

    /// <summary>The pointer is over <paramref name="key"/>, whose area is <paramref name="area"/> in the coordinates of <paramref name="host"/>; null takes the card away.</summary>
    public void Set(int? key, Visual? host = null, Rect area = default)
    {
        _host = host;
        _area = area;
        if (key == _key)
        {
            if (_card is not null) Place();
            return;
        }
        _key = key;
        _sm.PointerLeave();
        Hide();
        if (key is null) { _timer.Stop(); return; }
        _sm.PointerEnter();
        _clock.Restart();
        _timer.Start();
    }

    public void Clear() => Set(null);

    /// <summary>Moves the hover clock on by <paramref name="ms"/> (the timer does this in the app; tests call it).</summary>
    public void Advance(double ms)
    {
        _sm.Advance(ms);
        Update();
    }

    private void Tick()
    {
        _sm.Advance(_clock.Elapsed.TotalMilliseconds);
        _clock.Restart();
        Update();
    }

    private void Update()
    {
        if (_key is not { } key || _host is null) { Hide(); return; }
        var phase = _sm.Phase;
        if (phase is HoverPhase.Idle or HoverPhase.Waiting) { Hide(); return; }
        var view = phase == HoverPhase.Details ? CardView.Expanded : CardView.Compact;
        if (_shown is { } s && s.Key == key && s.View == view && view == CardView.Expanded) { Place(); return; }   // an expanded card stays as it is; the compact one shows the hold filling
        var card = _build(key, view, view == CardView.Compact ? _sm.WaitProgress : 1);
        if (card is null) { Hide(); return; }
        Hide();
        _layer = OverlayLayer.GetOverlayLayer(_host);
        if (_layer is null) return;
        card.IsHitTestVisible = false;
        _card = card;
        _shown = (key, view);
        _layer.Children.Add(card);
        Place();
    }

    private void Place()
    {
        if (_card is null || _layer is null || _host is null) return;
        _card.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = _card.DesiredSize;
        var topLeft = _host.TranslatePoint(_area.TopLeft, _layer) ?? default;
        var topRight = _host.TranslatePoint(_area.TopRight, _layer) ?? default;
        double room = _layer.Bounds.Width;
        double x = topRight.X + 10 + size.Width <= room ? topRight.X + 10 : Math.Max(0, topLeft.X - 10 - size.Width);
        double y = Math.Clamp(topLeft.Y - 8, 0, Math.Max(0, _layer.Bounds.Height - size.Height));
        Canvas.SetLeft(_card, x);
        Canvas.SetTop(_card, y);
    }

    private void Hide()
    {
        if (_card is not null) _layer?.Children.Remove(_card);
        _card = null;
        _shown = null;
    }

    public void Dispose()
    {
        _timer.Stop();
        Hide();
    }
}
