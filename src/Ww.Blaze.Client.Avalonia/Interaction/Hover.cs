using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Ww.Blaze.Client.Avalonia.Text;

namespace Ww.Blaze.Client.Avalonia.Interaction;

/// <summary>
/// The one hover behaviour (HoverPattern): set <c>Hover.Tip</c> to a string-table id on any control. The tip
/// (<c>&lt;id&gt;.tip</c>) shows after 0.15 s, a 2 px ember line fills while the details (<c>&lt;id&gt;.detail</c>) wait, and after 2.5 s
/// the same box grows with them. Leaving cancels, keyboard focus shows the tip, Shift opens the details at once.
/// </summary>
public static class Hover
{
    public static readonly AttachedProperty<string?> TipProperty =
        AvaloniaProperty.RegisterAttached<Control, string?>("Tip", typeof(Hover));

    private static readonly AttachedProperty<HoverBinding?> BindingProperty =
        AvaloniaProperty.RegisterAttached<Control, HoverBinding?>("Binding", typeof(Hover));

    static Hover() => TipProperty.Changed.AddClassHandler<Control>(OnTipChanged);

    public static string? GetTip(Control c) => c.GetValue(TipProperty);
    public static void SetTip(Control c, string? value) => c.SetValue(TipProperty, value);

    /// <summary>The tip box currently shown, for tests.</summary>
    public static TipBox? Current { get; internal set; }

    private static void OnTipChanged(Control c, AvaloniaPropertyChangedEventArgs e)
    {
        var binding = c.GetValue(BindingProperty);
        if (e.NewValue is null)
        {
            binding?.Dispose();
            c.SetValue(BindingProperty, null);
            return;
        }
        if (binding is null) c.SetValue(BindingProperty, new HoverBinding(c));
        else binding.Refresh();
    }

    private sealed class HoverBinding : IDisposable
    {
        private readonly Control _target;
        private readonly HoverStateMachine _sm;
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(30) };
        private readonly Stopwatch _clock = new();
        private TipBox? _box;
        private OverlayLayerHolder? _overlay;
        private TopLevel? _top;

        public HoverBinding(Control target)
        {
            _target = target;
            _sm = new HoverStateMachine(false);
            Refresh();
            _timer.Tick += (_, _) => Tick();
            target.PointerEntered += OnEnter;
            target.PointerExited += OnExit;
            target.GotFocus += OnFocus;
            target.LostFocus += OnLostFocus;
            target.DetachedFromVisualTree += (_, _) => Release();
            target.PointerPressed += OnPressed;
            target.PointerMoved += OnMoved;
        }

        /// <summary>The target was clicked or left the screen (the live screens rebuild): the tip ends and stays ended until the pointer enters again.</summary>
        private void Release()
        {
            _sm.PointerLeave();
            _sm.FocusChanged(false);
            _timer.Stop();
            Hide();
        }

        public void Refresh() => _sm.HasDetails = GetTip(_target) is { } id && UiStrings.Detail(id) is not null;

        // A click ends the tip, and the tip stays away until the pointer moves a little (the live screens rebuild under a resting pointer).
        private static Point? _pressedAt;
        private bool _inside, _began;

        private static bool Suppressed(PointerEventArgs e, Visual target)
        {
            if (_pressedAt is not { } at || TopLevel.GetTopLevel(target as Visual) is not { } top) return false;
            var p = e.GetPosition(top);
            if (Math.Abs(p.X - at.X) + Math.Abs(p.Y - at.Y) < 3) return true;
            _pressedAt = null;
            return false;
        }

        private void Begin() { _began = true; _sm.PointerEnter(); Start(); }
        private void OnEnter(object? s, PointerEventArgs e) { _inside = true; if (!Suppressed(e, _target)) Begin(); }
        private void OnMoved(object? s, PointerEventArgs e) { if (_inside && !_began && !Suppressed(e, _target)) Begin(); }
        private void OnExit(object? s, PointerEventArgs e) { _inside = false; _began = false; _sm.PointerLeave(); Update(); }
        private void OnPressed(object? s, PointerPressedEventArgs e)
        {
            if (TopLevel.GetTopLevel(_target) is { } top) _pressedAt = e.GetPosition(top);
            _began = false;
            Release();
        }
        private void OnFocus(object? s, RoutedEventArgs e) { _sm.FocusChanged(true); Start(); }
        private void OnLostFocus(object? s, RoutedEventArgs e) { _sm.FocusChanged(false); Update(); }

        private void OnKey(object? s, KeyEventArgs e)
        {
            if (e.Key is Key.LeftShift or Key.RightShift)
            {
                _sm.ShiftChanged(e.RoutedEvent == InputElement.KeyDownEvent);
                Update();
            }
        }

        private void Start()
        {
            Refresh();
            if (_top is null && TopLevel.GetTopLevel(_target) is { } top)
            {
                _top = top;
                top.AddHandler(InputElement.KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
                top.AddHandler(InputElement.KeyUpEvent, OnKey, RoutingStrategies.Tunnel);
            }
            _clock.Restart();
            _timer.Start();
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
            var phase = _sm.Phase;
            if (phase is HoverPhase.Idle or HoverPhase.Waiting)
            {
                if (phase == HoverPhase.Idle) _timer.Stop();
                Hide();
                return;
            }
            var id = GetTip(_target);
            if (id is null) { Hide(); return; }
            if (_box is null)
            {
                var layer = OverlayLayer.GetOverlayLayer(_target);
                if (layer is null) return;
                _overlay = new OverlayLayerHolder(layer);
                _box = new TipBox();
                layer.Children.Add(_box);
                Current = _box;
            }
            _box.Show(UiStrings.Tip(id), UiStrings.Detail(id), phase == HoverPhase.Details, _sm.ShowsWaitLine, _sm.WaitProgress);
            Place();
        }

        private void Place()
        {
            if (_box is null || _overlay is null) return;
            var layer = _overlay.Layer;
            _box.Measure(new Size(260, double.PositiveInfinity));
            var size = _box.DesiredSize;
            var below = _target.TranslatePoint(new Point(0, _target.Bounds.Height + 8), layer) ?? default;
            var above = _target.TranslatePoint(new Point(0, -size.Height - 8), layer) ?? default;
            var x = Math.Clamp(below.X, 0, Math.Max(0, layer.Bounds.Width - size.Width));
            var y = below.Y + size.Height > layer.Bounds.Height && above.Y >= 0 ? above.Y : below.Y;
            Canvas.SetLeft(_box, x);
            Canvas.SetTop(_box, y);
        }

        private void Hide()
        {
            if (_box is null) return;
            _overlay?.Layer.Children.Remove(_box);
            if (ReferenceEquals(Current, _box)) Current = null;
            _box = null;
            _overlay = null;
        }

        public void Dispose()
        {
            _timer.Stop();
            Hide();
            _target.PointerEntered -= OnEnter;
            _target.PointerExited -= OnExit;
            _target.PointerPressed -= OnPressed;
            _target.PointerMoved -= OnMoved;
            _target.GotFocus -= OnFocus;
            _target.LostFocus -= OnLostFocus;
            if (_top is not null)
            {
                _top.RemoveHandler(InputElement.KeyDownEvent, OnKey);
                _top.RemoveHandler(InputElement.KeyUpEvent, OnKey);
            }
        }
    }

    private sealed record OverlayLayerHolder(OverlayLayer Layer);
}

/// <summary>The tip box: one plain line, a wait line under it while details are pending, and the details when open.</summary>
public sealed class TipBox : Border
{
    private readonly TextBlock _tip = new() { TextWrapping = TextWrapping.Wrap, Classes = { "tip" } };
    private readonly Border _waitTrack = new() { Height = 2, CornerRadius = new CornerRadius(1), Margin = new Thickness(0, 8, 0, 0), ClipToBounds = true };
    private readonly Border _waitFill = new() { Height = 2, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _detail = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), Classes = { "tip-detail" } };

    public TipBox()
    {
        IsHitTestVisible = false;
        MaxWidth = 260;
        Padding = new Thickness(12, 10);
        CornerRadius = new CornerRadius(8);
        BorderThickness = new Thickness(1);
        BoxShadow = BoxShadows.Parse("0 12 32 0 #8c000000");
        _waitTrack.Child = _waitFill;
        Child = new StackPanel { Children = { _tip, _waitTrack, _detail } };
        _tip.Foreground = Application.Current!.FindResource("BzTextBrush") as IBrush;
        Background = Application.Current!.FindResource("BzRaisedBrush") as IBrush;
        BorderBrush = Application.Current!.FindResource("BzFaintBrush") as IBrush;
        _waitTrack.Background = Application.Current!.FindResource("BzHairlineBrush") as IBrush;
        _waitFill.Background = Application.Current!.FindResource("BzEmberBrush") as IBrush;
    }

    public string TipText => _tip.Text ?? "";
    public string? DetailText => _detail.IsVisible ? _detail.Text : null;
    public bool WaitLineVisible => _waitTrack.IsVisible;
    public double WaitFraction { get; private set; }

    public void Show(string tip, string? detail, bool detailsOpen, bool waitLine, double progress)
    {
        _tip.Text = tip;
        _detail.Text = detail;
        _detail.IsVisible = detailsOpen && detail is not null;
        _waitTrack.IsVisible = waitLine;
        WaitFraction = progress;
        _waitFill.Width = 232 * progress;
    }
}
