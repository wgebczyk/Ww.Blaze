using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Threading;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Interaction;

/// <summary>
/// A card that follows the hover pattern (plan M1.10, wired for live fights): the pointer rests on something for 0.15 s and its card shows compact, a hold of 2.5 s more grows it into the expanded card,
/// leaving takes it away. The thing hovered is a key (a creature's id, a power slot); <paramref name="build"/> makes the card for a key and a view, or null for none. The card is drawn in the overlay layer
/// beside the hovered area. The pointer may travel onto the card (a short grace after leaving the area keeps it), and the pin on the card keeps it on screen, expanded, until the pin is clicked again. The timing is the shared <see cref="HoverStateMachine"/>.
/// </summary>
public sealed class CardHover : IDisposable
{
    private readonly Func<int, CardView, double, bool, Control?> _build;
    private readonly HoverStateMachine _sm = new(true);
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly System.Diagnostics.Stopwatch _clock = new();
    private int? _key;
    private Visual? _host;
    private Rect _area;
    private Control? _card;
    private (int Key, CardView View)? _shown;
    private OverlayLayer? _layer;
    private readonly Dictionary<int, Control> _pinned = [];
    private bool _overCard;
    private bool _leaving;
    private double _graceMs;
    private const double GraceMs = 250;

    /// <param name="build">The card for a key, a view, how far the hold has gone (0 to 1, for the "hold to expand" line) and whether it is pinned.</param>
    public CardHover(Func<int, CardView, double, bool, Control?> build)
    {
        _build = build;
        _timer.Tick += (_, _) => Tick();
    }

    /// <summary>A control the card must stay above (its top is the lowest the card's bottom goes), such as the combat turn bar, so the card never hides its
    /// buttons (UI review L3). Null lets the card use the whole layer.</summary>
    public Func<Visual?>? Above { get; set; }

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
            _leaving = false;
            if (_card is not null) Place();
            return;
        }
        _key = key;
        _leaving = false;
        _sm.PointerLeave();
        Hide();
        if (key is null) { _timer.Stop(); return; }
        _sm.PointerEnter();
        _clock.Restart();
        _timer.Start();
    }

    public void Clear() => Set(null);

    /// <summary>The pointer left the area: the card stays a moment so the pointer can reach it (and its pin), then goes unless the pointer is on it.</summary>
    public void Leave()
    {
        if (_card is null || _key is null) { Clear(); return; }
        _leaving = true;
        _graceMs = GraceMs;
        _timer.Start();
    }

    /// <summary>The cards pinned now, for tests.</summary>
    public IReadOnlyDictionary<int, Control> Pinned => _pinned;

    /// <summary>Pins the card on screen: it grows to the expanded card and stays where it is until unpinned.</summary>
    public void Pin()
    {
        if (_card is null || _layer is null || _key is not { } key) return;
        var layer = _layer;
        var (x, y) = (Canvas.GetLeft(_card), Canvas.GetTop(_card));
        var pinned = _build(key, CardView.Expanded, 1, true);
        if (pinned is null) return;
        Hide();
        _leaving = false;
        _key = null;
        _sm.PointerLeave();
        Show(pinned, layer, x, y, () => Unpin(key));
        _pinned[key] = pinned;
        _timer.Stop();
    }

    public void Unpin(int key)
    {
        if (!_pinned.Remove(key, out var card)) return;
        (card.Parent as Panel)?.Children.Remove(card);
    }

    /// <summary>Builds every pinned card again where it is (the fight moved on); one that has nothing to show any more goes.</summary>
    public void Refresh()
    {
        foreach (var key in _pinned.Keys.ToList())
        {
            var old = _pinned[key];
            var layer = old.Parent as Panel;
            var fresh = _build(key, CardView.Expanded, 1, true);
            if (layer is null || fresh is null) { Unpin(key); continue; }
            var (x, y) = (Canvas.GetLeft(old), Canvas.GetTop(old));
            layer.Children.Remove(old);
            Show(fresh, layer, x, y, () => Unpin(key));
            _pinned[key] = fresh;
        }
    }

    public void ClearPinned() { foreach (var key in _pinned.Keys.ToList()) Unpin(key); }

    private static void Show(Control card, Panel layer, double x, double y, Action onPin)
    {
        card.PointerPressed += (_, e) => { if (OnPin(card, e.Source)) { onPin(); e.Handled = true; } };
        Canvas.SetLeft(card, x);
        Canvas.SetTop(card, y);
        layer.Children.Add(card);
        MakeMovable(card, layer);
    }

    /// <summary>How much of a dragged pinned card must stay inside the window (px of its width, and of its height from the top edge).</summary>
    private const double KeepWidth = 80, KeepHeight = 48;

    /// <summary>A pinned card can be dragged by its body (left button); it can't be pushed out of the window, so its header always stays reachable.</summary>
    private static void MakeMovable(Control card, Panel layer)
    {
        Point? from = null;
        (double X, double Y) start = default;
        card.Cursor = new Cursor(StandardCursorType.SizeAll);
        card.PointerPressed += (_, e) =>
        {
            if (e.Handled || !e.GetCurrentPoint(card).Properties.IsLeftButtonPressed) return;
            from = e.GetPosition(layer);
            start = (Canvas.GetLeft(card), Canvas.GetTop(card));
            e.Pointer.Capture(card);
            e.Handled = true;
        };
        card.PointerMoved += (_, e) =>
        {
            if (from is not { } f) return;
            var at = e.GetPosition(layer);
            double w = card.Bounds.Width, h = card.Bounds.Height;
            double x = start.X + at.X - f.X, y = start.Y + at.Y - f.Y;
            Canvas.SetLeft(card, Math.Clamp(x, Math.Min(0, KeepWidth - w), Math.Max(0, layer.Bounds.Width - Math.Min(KeepWidth, w))));
            Canvas.SetTop(card, Math.Clamp(y, 0, Math.Max(0, layer.Bounds.Height - Math.Min(KeepHeight, h))));
            e.Handled = true;
        };
        card.PointerReleased += (_, e) =>
        {
            if (from is null) return;
            from = null;
            e.Pointer.Capture(null);
            e.Handled = true;
        };
    }

    private static bool OnPin(Control card, object? source)
    {
        for (var v = source as Visual; v is not null && !ReferenceEquals(v, card); v = v.GetVisualParent())
            if (v is Control { Tag: "pin" }) return true;
        return false;
    }

    /// <summary>Moves the hover clock on by <paramref name="ms"/> (the timer does this in the app; tests call it).</summary>
    public void Advance(double ms)
    {
        _sm.Advance(ms);
        Update();
    }

    private void Tick()
    {
        var ms = _clock.Elapsed.TotalMilliseconds;
        _sm.Advance(ms);
        _clock.Restart();
        if (_leaving && !_overCard)
        {
            _graceMs -= ms;
            if (_graceMs <= 0) { Clear(); return; }
        }
        Update();
    }

    private void Update()
    {
        if (_key is not { } key || _host is null || _pinned.ContainsKey(key)) { Hide(); return; }
        var phase = _sm.Phase;
        if (phase is HoverPhase.Idle or HoverPhase.Waiting) { Hide(); return; }
        var view = phase == HoverPhase.Details ? CardView.Expanded : CardView.Compact;
        if (_shown is { } s && s.Key == key && s.View == view && view == CardView.Expanded) { Place(); return; }   // an expanded card stays as it is; the compact one shows the hold filling
        var card = _build(key, view, view == CardView.Compact ? _sm.WaitProgress : 1, false);
        if (card is null) { Hide(); return; }
        Hide();
        _layer = OverlayLayer.GetOverlayLayer(_host);
        if (_layer is null) return;
        card.PointerEntered += (_, _) => _overCard = true;
        card.PointerExited += (_, _) => { _overCard = false; if (_key is not null) Leave(); };
        card.PointerPressed += (_, e) => { if (OnPin(card, e.Source)) { Pin(); e.Handled = true; } };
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
        double floor = _layer.Bounds.Height;
        if (Above?.Invoke() is { } above && above.TranslatePoint(default, _layer) is { } top) floor = Math.Min(floor, top.Y - 6);
        double y = Math.Clamp(topLeft.Y - 8, 0, Math.Max(0, floor - size.Height));
        Canvas.SetLeft(_card, x);
        Canvas.SetTop(_card, y);
    }

    private void Hide()
    {
        if (_card is not null) _layer?.Children.Remove(_card);
        _card = null;
        _shown = null;
        _overCard = false;
    }

    public void Dispose()
    {
        _timer.Stop();
        Hide();
        ClearPinned();
    }
}
