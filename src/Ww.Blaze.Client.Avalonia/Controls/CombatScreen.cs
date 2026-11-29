using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Controls;

internal static class PanelText
{
    /// <summary>12 px bold caps with .08 em letter spacing (the board's small headings).</summary>
    public static TextBlock Caps(string text, string colour = "Muted") => new()
    {
        Text = text.ToUpperInvariant(), FontSize = 11, LineHeight = 14, FontWeight = FontWeight.Bold, LetterSpacing = 1.2,
        Foreground = ShellRes.Brush(colour),
    };
}

/// <summary>A creature in the aimed area as a small fixed-size chip: its grid token and a short value (hit chance, a dash without a line of sight, or the walking cost of an out-of-reach target). The rest is in the hover text.</summary>
public sealed class BzTargetChip : Control
{
    public const double ChipWidth = 92, ChipHeight = 36;
    private readonly string _short;
    private readonly bool _seen;
    private readonly bool _more;
    /// <summary>The creature can be seen from the origin (false: dashed and dim, no line of sight).</summary>
    public bool Seen => _seen;

    /// <param name="more">The chip is the "+N" that stands for creatures that do not fit: no token.</param>
    public BzTargetChip(string value, bool seen, string tip, bool more = false)
    {
        _short = value; _seen = seen; _more = more;
        Width = ChipWidth; Height = ChipHeight;
        ToolTip.SetTip(this, tip);
    }

    public override void Render(DrawingContext ctx)
    {
        var paper = this.ColorOf("Paper"); var ink = this.ColorOf("Ink");
        var box = new Rect(0.75, 0.75, ChipWidth - 1.5, ChipHeight - 1.5);
        ctx.DrawRectangle(new SolidColorBrush(_seen ? Color.Parse("#efe3c6") : Color.Parse("#ddd3bd")),
            _seen ? new Pen(new SolidColorBrush(ink, 0.55), 1) : new Pen(new SolidColorBrush(this.ColorOf("InkFaint")), 1, new DashStyle([3, 2], 0)), box);
        var family = Application.Current!.FindResource("BzBodyFont") as FontFamily ?? FontFamily.Default;
        double x = 8;
        if (!_more)
        {
            using (ctx.PushOpacity(_seen ? 1 : 0.55)) InitiativeBadge.Draw(ctx, false, new Point(6, 5), 26, paper, ink, this.ColorOf("Rubric"));
            x = 38;
        }
        var f = new FormattedText(_short, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(family, FontStyle.Normal, FontWeight.Bold), 16,
            new SolidColorBrush(_seen ? this.ColorOf("Verdigris") : Color.Parse("#8a7b63")));
        ctx.DrawText(f, new Point(x + (ChipWidth - x - 8 - f.Width) / 2, (ChipHeight - f.Height) / 2));
    }
}

/// <summary>The targeting panel: a Current Level 2 frame with a row of target chips, Cancel, and Confirm as the one primary. It never changes height: a hovered target brings and takes away chips, and the log under the panel must not move with them.
/// What a chip says in full (damage, why it is out of reach) is in its hover text.</summary>
public sealed class BzTargetsPanel : UserControl
{
    public const double PanelHeight = 162;
    private const int MaxChips = 4;

    public BzTargetsPanel(TargetsModel m, ICombatActions? actions = null)
    {
        Width = 470;
        Height = PanelHeight;
        string extra = string.IsNullOrEmpty(m.Note) ? "" : "\n" + m.Note;
        var chips = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Height = BzTargetChip.ChipHeight, Margin = new Thickness(0, 8, 0, 10) };
        var shown = m.Rows.Count > MaxChips ? m.Rows.Take(MaxChips - 1).ToList() : m.Rows.ToList();
        foreach (var t in shown) chips.Children.Add(new BzTargetChip(t.Short.Length > 0 ? t.Short : "·", t.HasLineOfSight, $"{t.Name}: {t.Text}{extra}"));
        if (m.Rows.Count > shown.Count)
            chips.Children.Add(new BzTargetChip($"+{m.Rows.Count - shown.Count}", true, string.Join("\n", m.Rows.Skip(shown.Count).Select(t => $"{t.Name}: {t.Text}")), more: true));
        if (m.Rows.Count == 0) chips.Children.Add(new TextBlock { Text = m.Note ?? "Point at a target.", FontSize = 14, FontStyle = FontStyle.Italic, Foreground = ShellRes.Brush("Dim"), VerticalAlignment = VerticalAlignment.Center });

        var cancel = new BzButton { Content = "Cancel", Kind = ButtonKind.Ghost };
        var confirm = new BzButton { Content = m.ConfirmText, Kind = ButtonKind.Primary, IsEnabled = m.CanConfirm };
        if (actions is not null) { cancel.Click += (_, _) => actions.CancelClicked(); confirm.Click += (_, _) => actions.ConfirmClicked(); }
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            Children = { cancel, confirm },
        };
        // the explanation sits beside the buttons: up to three small lines, the rest of the row
        var note = new TextBlock
        {
            Text = m.Rows.Count == 0 ? "" : m.Note ?? "", FontSize = 12.5, LineHeight = 15, MaxLines = 3, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = ShellRes.Brush("InkSoft"), FontStyle = FontStyle.Italic, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0),
        };
        var bottom = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Height = 48 };
        bottom.Children.Add(note);
        Grid.SetColumn(buttons, 1);
        bottom.Children.Add(buttons);

        Content = new BzFrame
        {
            Level = 2, State = FrameState.Current, Padding = new Thickness(16, 12),
            Content = new StackPanel { Children = { PanelText.Caps(m.Heading, "Rubric"), chips, bottom } },
        };
    }
}

/// <summary>The combat log: Level 1 rows, the dice in the tip and the consequence in the long hover (ids on each row).</summary>
public sealed class BzCombatLog : UserControl
{
    /// <param name="framed">false in the docked log of the Room layout: the dock is the panel, so no frame of its own.</param>
    public BzCombatLog(CombatLogModel m, double width = 470, bool framed = true, string hint = "hover a row")
    {
        Width = width;
        var title = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 6) };
        title.Children.Add(new TextBlock { Text = "Combat log", Classes = { "frame-title" } });
        var hintText = new TextBlock { Text = hint, Classes = { "voice" }, FontSize = 13, VerticalAlignment = VerticalAlignment.Bottom };
        Grid.SetColumn(hintText, 1);
        title.Children.Add(hintText);

        var divider = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*"), ColumnSpacing = 10, Margin = new Thickness(0, 0, 0, 6) };
        divider.Children.Add(new Border { Height = 1, Background = ShellRes.Brush("Rule"), VerticalAlignment = VerticalAlignment.Center });
        var round = PanelText.Caps($"Round {m.Round - m.Rows.Count(r => r.RoundDivider)}");   // the round of the first row shown; dividers inside the list open the later ones
        Grid.SetColumn(round, 1);
        divider.Children.Add(round);
        var line2 = new Border { Height = 1, Background = ShellRes.Brush("Rule"), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(line2, 2);
        divider.Children.Add(line2);
        var startsWithDivider = m.Rows.Count > 0 && m.Rows[0].RoundDivider;   // the rows already open with their own round divider


        // Kit .log-row: no frame, one rule underneath; who in ink, outcome bold in its colour.
        var rows = new StackPanel();
        if (!startsWithDivider) rows.Children.Add(divider);
        int lastDivider = -1;   // rows above the newest round divider belong to earlier rounds and are dimmed (board: .log-row.old)
        for (int i = 0; i < m.Rows.Count; i++) if (m.Rows[i].RoundDivider) lastDivider = i;
        bool anyDivider = lastDivider >= 0;
        for (int i = 0; i < m.Rows.Count; i++)
        {
            var r = m.Rows[i];
            if (r.RoundDivider) { rows.Children.Add(RoundDividerRow(r.Text)); continue; }
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
            var who = new TextBlock { FontSize = 14, LineHeight = 19, TextTrimming = TextTrimming.CharacterEllipsis };
            who.Inlines!.Add(new Run(r.Text));
            if (r.Power is not null) who.Inlines.Add(new Run(" · " + r.Power) { FontStyle = FontStyle.Italic, Foreground = ShellRes.Brush("InkSoft") });
            g.Children.Add(who);
            var res = new TextBlock
            {
                Text = r.Result, FontSize = 14, LineHeight = 19, FontWeight = FontWeight.Bold, Foreground = ShellRes.Brush(ToneColour(r.Tone)), VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(res, 1);
            g.Children.Add(res);
            var row = new Border { Padding = new Thickness(6, 3), BorderBrush = ShellRes.Brush("RuleSoft"), BorderThickness = new Thickness(0, 0, 0, 1), Child = g }; // fills the panel, whatever the frame's reserved outset leaves
            if (anyDivider && i < lastDivider) row.Opacity = 0.6;
            Hover.SetTip(row, r.HoverId);
            rows.Children.Add(row);
        }

        // The log takes the height the column leaves it and never more: the header stays, the rows scroll and keep the newest in view, so a long log cannot push the column around.
        rows.VerticalAlignment = VerticalAlignment.Bottom;   // few rows sit at the bottom of the log, newest last (board: column-reverse)
        var rowsHost = new Grid { Children = { rows } };
        var scroll = new ScrollViewer
        {
            Content = rowsHost, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        scroll.SizeChanged += (_, e) => rowsHost.MinHeight = e.NewSize.Height;
        scroll.ScrollChanged += (_, e) => { if (e.ExtentDelta.Y != 0 || e.ViewportDelta.Y != 0) scroll.ScrollToEnd(); };
        scroll.AttachedToVisualTree += (_, _) => global::Avalonia.Threading.Dispatcher.UIThread.Post(scroll.ScrollToEnd);
        var body = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Children = { title, scroll } };
        Grid.SetRow(scroll, 1);
        if (framed) Content = new BzFrame { Level = 2, Padding = new Thickness(16, 12), Content = body };
        else Content = body;
    }

    /// <summary>"Round N" between rules, where a round starts in the log; the rows of the rounds before stay above it.</summary>
    private static Control RoundDividerRow(string text)
    {
        var d = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*"), ColumnSpacing = 10, Margin = new Thickness(0, 6, 0, 6) };
        d.Children.Add(new Border { Height = 1, Background = ShellRes.Brush("Rule"), VerticalAlignment = VerticalAlignment.Center });
        var t = PanelText.Caps(text);
        Grid.SetColumn(t, 1);
        d.Children.Add(t);
        var l2 = new Border { Height = 1, Background = ShellRes.Brush("Rule"), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(l2, 2);
        d.Children.Add(l2);
        return d;
    }

    private static string ToneColour(LogTone t) => t switch
    {
        LogTone.Hurt => "Red",
        LogTone.Good or LogTone.Hit => "Green",
        LogTone.Note => "Gold",
        _ => "Dim",
    };
}

/// <summary>Legend under the grid: small swatches with a name, each a hover target (map key as small tips).</summary>
public sealed class BzMapKey : UserControl
{
    private static readonly (string Id, string Name)[] Items =
    [
        ("key.wall", "Wall"), ("key.pillar", "Pillar"), ("key.door", "Door"), ("key.entrance", "Entrance"),
        ("key.rubble", "Rubble"), ("key.reach", "Reach"), ("key.area", "Area"), ("key.hatched", "No line of sight"),   // Parchment kit "Combat" map key
    ];

    /// <summary>An 18 px swatch drawn like the thing it names (kit: map key).</summary>
    private sealed class Swatch(string id) : Control
    {
        protected override Size MeasureOverride(Size available) => new(18, 18);

        public override void Render(DrawingContext ctx)
        {
            var box = new Rect(0.5, 0.5, 17, 17);
            var ink = new SolidColorBrush(Color.Parse("#2b2118"));
            var edge = new Pen(new SolidColorBrush(Color.FromArgb(90, 43, 33, 24)), 1);
            void Stripes(Color c, double pitch, double w, bool up)
            {
                var pen = new Pen(new SolidColorBrush(c), w);
                using (ctx.PushClip(box))
                    for (double x = -18; x < 36; x += pitch * Math.Sqrt(2))
                        ctx.DrawLine(pen, up ? new Point(x, 18) : new Point(x, 0), up ? new Point(x + 18, 0) : new Point(x + 18, 18));
            }
            switch (id)
            {
                case "key.wall":
                    ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#cdbb93")), new Pen(ink, 1.5), box);
                    Stripes(Color.Parse("#2b2118"), 4, 1.5, true);
                    break;
                case "key.pillar":
                    ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#e9d9b0")), edge, box);
                    ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#cdbb93")), new Pen(ink, 1.3), new RoundedRect(new Rect(3.5, 3.5, 11, 11), 2.5));
                    Stripes(Color.Parse("#2b2118"), 4, 1.2, true);
                    break;
                case "key.entrance":
                    ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#e9d9b0")), edge, box);
                    ctx.DrawLine(new Pen(new SolidColorBrush(Color.Parse("#a8801f")), 2), new Point(2.5, 1), new Point(2.5, 17));
                    ctx.DrawLine(new Pen(new SolidColorBrush(Color.Parse("#a8801f")), 2), new Point(15.5, 1), new Point(15.5, 17));
                    ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Color.Parse("#9e2a1f")), 1.6, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Geometry.Parse("M7 5 L11.5 9 L7 13"));
                    break;
                case "key.door":
                    ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#e9d9b0")), edge, box);
                    ctx.DrawLine(new Pen(new SolidColorBrush(Color.Parse("#a8801f")), 3, new DashStyle([1.3, 1], 0)), new Point(1, 9), new Point(17, 9));
                    break;
                case "key.rubble":
                    ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(26, 90, 62, 30)), edge, box);
                    foreach (var (x, y, r) in new[] { (5.0, 6.0, 2.4), (12.0, 5.0, 1.4), (11.0, 12.0, 2.6), (4.0, 14.0, 1.4) })
                        ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#c9b285")), new Pen(ink, 1), new Point(x, y), r, r);
                    break;
                case "key.reach":
                    ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(46, 47, 74, 122)), new Pen(new SolidColorBrush(Color.FromArgb(150, 47, 74, 122)), 1), box);
                    break;
                case "key.area":
                    ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(51, 158, 42, 31)), new Pen(new SolidColorBrush(Color.FromArgb(170, 158, 42, 31)), 1), box);
                    break;
                default:
                    ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(150, 158, 42, 31)), 1), box);
                    Stripes(Color.FromArgb(153, 158, 42, 31), 3, 1.2, false);
                    break;
            }
        }
    }

    public BzMapKey()
    {
        // CombatIlluminated: a Level 1 strip under the combat log, caption and items wrapping (gap 12 x 6).
        Width = 470;
        var g = new WrapPanel { ItemSpacing = 12, LineSpacing = 6 };
        var caption = PanelText.Caps("Map key");
        caption.VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(caption);
        for (var i = 0; i < Items.Length; i++)
        {
            var (id, name) = Items[i];
            var item = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            item.Children.Add(new Swatch(id) { VerticalAlignment = VerticalAlignment.Center });
            item.Children.Add(new TextBlock { Text = name, FontSize = 13, LineHeight = 18 });
            Hover.SetTip(item, id);
            g.Children.Add(item);
        }
        // 4 px in on each side: the Level 2 panels above have their paper inside the inner rule, and the key's single rule lines up with it.
        Content = new BzFrame { Level = 1, Margin = new Thickness(BzFrame.InsetOf(2) - 1, 0), Padding = new Thickness(14 - 1, 6 - 1), Content = g };
    }
}

/// <summary>The room-type marker in the corner of the grid area (barracks) with its label.</summary>
public sealed class BzRoomMarker : Control
{
    private static readonly Geometry Icon = Geometry.Parse("M4 4 V20 M20 4 V20 M4 9 H20 M4 15 H20 M7 9 V7 H11 V9 M7 15 V13 H11 V15");

    protected override Size MeasureOverride(Size available) => new(56, 56);

    public override void Render(DrawingContext ctx)
    {
        var ink = this.ColorOf("Ink");
        ctx.DrawRectangle(new SolidColorBrush(this.ColorOf("Paper")), new Pen(new SolidColorBrush(this.ColorOf("Rubric")), 1.5), new Rect(0.75, 0.75, 54.5, 54.5));
        ctx.DrawRectangle(null, new Pen(new SolidColorBrush(this.ColorOf("Rubric"), 0.5), 1), new Rect(3.5, 3.5, 49, 49));
        using (ctx.PushTransform(Matrix.CreateScale(28 / 24.0, 28 / 24.0) * Matrix.CreateTranslation(14, 14)))
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(ink), 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Icon);
    }
}

/// <summary>The reaction prompt (ReactionPrompt board): a Level 2 frame in the Current state, who can react and with what, Pass (secondary) and Use (the one primary).</summary>
public sealed class BzReactionPrompt : UserControl
{
    public BzReactionPrompt(ReactionPromptModel m, ICombatActions? actions = null)
    {
        Width = 600;
        var title = new TextBlock { FontSize = 23, LineHeight = 28, FontFamily = (FontFamily)Application.Current!.FindResource("BzTitleFont")!, Foreground = ShellRes.Brush("Ink"), TextWrapping = TextWrapping.Wrap };
        title.Inlines!.Add(new Run(m.HeroName) { FontWeight = FontWeight.Bold });
        title.Inlines.Add(new Run(" can react: "));
        title.Inlines.Add(new Run(m.ReactionName) { FontWeight = FontWeight.Bold });

        var pass = new BzButton { Content = "Pass", Kind = ButtonKind.Secondary };
        var use = new BzButton { Content = $"Use {m.ReactionName}", Kind = ButtonKind.Primary };
        if (actions is not null)
        {
            pass.Click += (_, _) => actions.PassClicked();
            use.Click += (_, _) => actions.ReactClicked();
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Right, Children = { pass, use } };

        var note = new TextBlock { Text = "One reaction per round", FontSize = 14, Foreground = ShellRes.Brush("InkSoft") };
        Hover.SetTip(note, "reaction.once");

        Content = new BzFrame
        {
            Level = 2, State = FrameState.Current, Padding = new Thickness(25, 23),
            Content = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    PanelText.Caps("Reaction", "Rubric"),
                    title,
                    new TextBlock { Text = m.Situation, FontSize = 17, LineHeight = 24, FontStyle = FontStyle.Italic, TextWrapping = TextWrapping.Wrap, Foreground = ShellRes.Brush("InkSoft") },
                    buttons, note,
                },
            },
        };
    }
}

/// <summary>The dark shade round the room (board P2Room: everything outside the room in #24170c at 55 %, blurred): darkest far from the room, fading out across its edge. Drawn as stacked frames, each a little further out.</summary>
public sealed class BzRoomShade : Control
{
    private const int Steps = 28;
    private const double Reach = 2.6;   // the fade spans this many sigmas either side of the room's edge
    public const double FadeReach = Reach;
    private static readonly Color Ink = Color.Parse("#24170c");
    private const double Strength = 0.55;

    public IReadOnlyList<Rect> Holes { get; private set; } = [];
    public double Sigma { get; private set; } = 14;
    /// <summary>Corner radius of the shade's edge at the room's own edge (px); frames further out are rounder, the ones further in a little less round.</summary>
    public double CornerRadius { get; set; } = 40;

    private double _drawnRadius;

    public BzRoomShade() => IsHitTestVisible = false;

    /// <summary>The areas the shade keeps clear (the room and what sticks out of it at the exits), already widened by the clear gap.</summary>
    public void Set(IReadOnlyList<Rect> holes, double sigma)
    {
        if (holes.SequenceEqual(Holes) && sigma == Sigma && CornerRadius == _drawnRadius) return;
        _drawnRadius = CornerRadius;
        Holes = holes;
        Sigma = sigma;
        InvalidateVisual();
    }

    private static double Phi(double x)
    {
        // normal CDF (Abramowitz-Stegun 7.1.26 for erf)
        double z = Math.Abs(x) / Math.Sqrt(2), t = 1 / (1 + 0.3275911 * z);
        double erf = 1 - (((((1.061405429 * t - 1.453152027) * t) + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t * Math.Exp(-z * z);
        return 0.5 * (1 + (x < 0 ? -erf : erf));
    }

    public override void Render(DrawingContext ctx)
    {
        if (Holes.Count == 0 || Sigma <= 0) return;
        var all = new Rect(Bounds.Size);
        var outer = new RectangleGeometry(all);
        double prev = 0;
        for (var i = 0; i < Steps; i++)
        {
            double e = (-1 + 2.0 * i / (Steps - 1)) * Reach * Sigma;          // how far this frame's edge is from the room's (outside is positive)
            double wanted = Strength * Phi(e / Sigma);   // darkness reached just past this edge
            double a = 1 - (1 - wanted) / (1 - prev);
            prev = wanted;
            if (a <= 0.001) continue;
            Geometry? inside = null;
            foreach (var hole in Holes)
            {
                var inner = hole.Inflate(e);
                if (inner.Width <= 0 || inner.Height <= 0) continue;
                var g = Rounded(inner, Math.Max(0, CornerRadius + e));   // rounder the further out, so the corners stay round across the fade
                inside = inside is null ? g : new CombinedGeometry(GeometryCombineMode.Union, inside, g);
            }
            ctx.DrawGeometry(new SolidColorBrush(Ink, a), null, inside is null ? outer : new CombinedGeometry(GeometryCombineMode.Exclude, outer, inside));
        }
    }

    /// <summary>A rectangle with rounded corners.</summary>
    private static StreamGeometry Rounded(Rect inner, double r)
    {
        var g = new StreamGeometry();
        using var gc = g.Open();
        r = Math.Min(r, Math.Min(inner.Width, inner.Height) / 2);
        var sz = new Size(r, r);
        gc.BeginFigure(new Point(inner.Left + r, inner.Top), true);
        gc.LineTo(new Point(inner.Right - r, inner.Top));
        if (r > 0) gc.ArcTo(new Point(inner.Right, inner.Top + r), sz, 0, false, SweepDirection.Clockwise);
        gc.LineTo(new Point(inner.Right, inner.Bottom - r));
        if (r > 0) gc.ArcTo(new Point(inner.Right - r, inner.Bottom), sz, 0, false, SweepDirection.Clockwise);
        gc.LineTo(new Point(inner.Left + r, inner.Bottom));
        if (r > 0) gc.ArcTo(new Point(inner.Left, inner.Bottom - r), sz, 0, false, SweepDirection.Clockwise);
        gc.LineTo(new Point(inner.Left, inner.Top + r));
        if (r > 0) gc.ArcTo(new Point(inner.Left + r, inner.Top), sz, 0, false, SweepDirection.Clockwise);
        gc.EndFigure(true);
        return g;
    }
}

/// <summary>A small 34 px square icon-only button over the map (zoom in, zoom out, centre): paper with a 1.5 px ink outline, tinted on hover.</summary>
public sealed class BzMapButton : Control
{
    private const double Size = 34;
    private readonly Geometry _icon;
    private readonly Action _click;

    public BzMapButton(string iconPath, string tip, Action click)
    {
        _icon = Geometry.Parse(iconPath);
        _click = click;
        Cursor = new Cursor(StandardCursorType.Hand);
        ToolTip.SetTip(this, tip);
    }

    protected override Size MeasureOverride(Size available) => new(Size, Size);

    protected override void OnPointerEntered(PointerEventArgs e) { base.OnPointerEntered(e); InvalidateVisual(); }
    protected override void OnPointerExited(PointerEventArgs e) { base.OnPointerExited(e); InvalidateVisual(); }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.InitialPressMouseButton == MouseButton.Left && new Rect(Bounds.Size).Contains(e.GetPosition(this))) _click();
    }

    public override void Render(DrawingContext ctx)
    {
        var box = new Rect(0.75, 0.75, Size - 1.5, Size - 1.5);
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse(IsPointerOver ? "#e3d3ae" : "#efe3c6"), 0.92), new Pen(this.Brush("Ink"), 1.5), box, 3, 3);
        const double icon = 18;
        using (ctx.PushTransform(Matrix.CreateScale(icon / 24, icon / 24) * Matrix.CreateTranslation((Size - icon) / 2, (Size - icon) / 2)))
            ctx.DrawGeometry(null, new Pen(this.Brush("Ink"), 1.8 * 24 / icon, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), _icon);
    }
}

/// <summary>Where the player has panned the combat map, kept by the live view so a rebuilt screen (every change rebuilds it) keeps the map where it was. Offsets from the centred position, in px.</summary>
public sealed class MapPan
{
    public double X, Y;
    /// <summary>Zoom of the map on top of the size that fits the window (the + and - buttons).</summary>
    public double Zoom = 1;
    public void Reset() { X = 0; Y = 0; }
}

/// <summary>
/// The Combat screen in the Try 2 "Room" layout (design boards P2Room and P2Targeting), made to follow the window: the map is the central element and fills all of it, and the controls float over it
/// at a fixed size (1x, or the player's UI scale of 1.5x or 2x, never more than the window can hold): the turn order strip at the top, the party at the top left, the targeting prompt above the
/// turn bar, the turn bar at the bottom and the combat log docked at the right, full height. The map can be panned (the left button dragged outside the room grid, where the cursor is a hand; or Ctrl and the left button, or the middle button, anywhere; limited, with a rubber band; C centres it again)
/// and the controls cover whatever of it lies under them. The shell hides its top bar and rail for it (<see cref="AppShell.SetImmersive"/>).
/// </summary>
public sealed class BzCombatScreen : UserControl
{
    /// <summary>The size the controls were designed for (the board: 1600 × 900); below it they shrink so they never cover the whole map.</summary>
    public const double DesignWidth = 1500, DesignHeight = 860;
    public const double DockWidth = 360, BarHeight = 172, StripBottom = 84;
    private const double PartyLeft = 18, PartyWidth = BzPartyPanel.PanelWidth;

    private readonly Grid _root = new() { Background = new SolidColorBrush(Color.Parse("#e8dbbb")) };
    private readonly Canvas _holder = new() { Background = Brushes.Transparent, ClipToBounds = true };
    private readonly List<(LayoutTransformControl Wrap, Thickness Margin)> _scaled = [];
    private readonly MapPan _pan;
    private readonly BzRoomShade _shade = new();
    private double _scale = 1;
    private BzTargetsPanel? _targets;
    private LayoutTransformControl? _targetsWrap;
    private Point? _dragFrom;
    private (double X, double Y) _panFrom;

    public BzCombatScreen(CombatScreenModel m, ICombatActions? actions = null, PartyRailModel? rail = null, Action? menu = null, MapPan? pan = null)
    {
        Model = m;
        Actions = actions;
        _pan = pan ?? new MapPan();
        TurnBar = new BzTurnBar(m.TurnBar, actions, room: true);
        Initiative = m.Initiative is null ? null : new BzInitiativeBar(m.Initiative, double.NaN);

        // the map: the tilted field on a surface that can be panned
        var grid = new BzCombatGrid { State = m.Grid, TileSize = 40 };
        if (actions is not null)
        {
            grid.SquarePressed += (c, r) => actions.TileClicked(c - 1, r - 1);
            grid.SquareHovered += sq => actions.TileHovered(sq is { } s ? s.Col - 1 : -1, sq is { } t ? t.Row - 1 : -1);
        }
        GridControl = grid;
        _holder.Children.Add(_shade);   // under the grid: the room floor covers the part of it that would reach in
        _holder.Children.Add(grid);
        _holder.AddHandler(PointerPressedEvent, PanStart, RoutingStrategies.Tunnel);
        _holder.AddHandler(PointerMovedEvent, PanMove, RoutingStrategies.Tunnel);
        _holder.AddHandler(PointerReleasedEvent, PanEnd, RoutingStrategies.Tunnel);
        _holder.SizeChanged += (_, e) => Layout(e.NewSize);
        _root.Children.Add(_holder);

        // the controls over the map: each at its edge, at the UI scale
        if (Initiative is not null) Float(Initiative, HorizontalAlignment.Center, VerticalAlignment.Top, new Thickness(0, 14, DockWidth, 0));
        if (m.Notice is not null)
            Float(new TextBlock { Text = m.Notice, Width = 600, FontSize = 15, Foreground = ShellRes.Brush("Rubric"), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center },
                HorizontalAlignment.Center, VerticalAlignment.Top, new Thickness(0, 88, DockWidth, 0));
        if (rail is not null) Float(new BzPartyPanel(rail), HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(PartyLeft, 150, 0, 0));
        Float(TurnBar, HorizontalAlignment.Center, VerticalAlignment.Bottom, new Thickness(0, 0, DockWidth, 0));
        Float(MapButtons(), HorizontalAlignment.Right, VerticalAlignment.Top, new Thickness(0, StripBottom + 8, DockWidth + 14, 0));
        if (m.Targets is not null) { _targets = new BzTargetsPanel(m.Targets, actions); PlaceTargets(_targets); }
        Float(Dock(m, menu), HorizontalAlignment.Right, VerticalAlignment.Stretch, default);

        if (m.Reaction is not null)
            _root.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse("#0a0705"), 0.55),
                Child = new BzReactionPrompt(m.Reaction, actions) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            });
        if (m.Result is not null)
        {
            var again = new BzButton { Content = m.Result.ButtonText, Kind = ButtonKind.Primary, HorizontalAlignment = HorizontalAlignment.Center };
            if (actions is not null) again.Click += (_, _) => actions.NewFightClicked();
            _root.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse("#0a0705"), 0.55),
                Child = new BzFrame
                {
                    Level = 3, State = m.Result.Won ? FrameState.Normal : FrameState.Danger, Width = 520, Padding = new Thickness(19, 15),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Content = new StackPanel
                    {
                        Spacing = 14,
                        Children =
                        {
                            new TextBlock { Text = m.Result.Title, FontSize = 34, LineHeight = 40, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center,
                                FontFamily = (FontFamily)Application.Current!.FindResource("BzTitleFont")!, Foreground = ShellRes.Brush(m.Result.Won ? "Ink" : "Rubric") },
                            new BzDivider { StyleKind = DividerStyle.Ornate, Width = 260, HorizontalAlignment = HorizontalAlignment.Center },
                            new TextBlock { Text = m.Result.Text, FontSize = 17, LineHeight = 24, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Foreground = ShellRes.Brush("InkSoft") },
                            again,
                        },
                    },
                },
            });
        }
        SizeChanged += (_, e) => Layout(e.NewSize);
        Content = _root;
    }

    private LayoutTransformControl Float(Control c, HorizontalAlignment h, VerticalAlignment v, Thickness margin)
    {
        var wrap = new LayoutTransformControl { Child = c, HorizontalAlignment = h, VerticalAlignment = v };
        _scaled.Add((wrap, margin));
        _root.Children.Add(wrap);
        return wrap;
    }

    /// <summary>The right dock (board P2Room: 360 wide, top to bottom): a header with the game mark and Menu, the room name and where it is, then the combat log filling the rest, and a hint line under it.</summary>
    private static Control Dock(CombatScreenModel m, Action? menu)
    {
        var title = (FontFamily)Application.Current!.FindResource("BzTitleFont")!;
        var menuIcon = new global::Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse("M4 7 H20 M4 12 H20 M4 17 H20"), Stroke = ShellRes.Brush("Ink"), StrokeThickness = 1.8, StrokeLineCap = PenLineCap.Round,
            Width = 16, Height = 16, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center,
        };
        var menuButton = new BzButton
        {
            Kind = ButtonKind.Ghost, Size = ButtonSize.Small, VerticalAlignment = VerticalAlignment.Center,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { menuIcon, new TextBlock { Text = "Menu", FontFamily = title, FontWeight = FontWeight.Bold, FontSize = 15, VerticalAlignment = VerticalAlignment.Center, TextDecorations = TextDecorations.Underline } } },
        };
        if (menu is not null) menuButton.Click += (_, _) => menu();
        var mark = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        mark.Children.Add(new TextBlock { Text = "Blaze", FontFamily = title, FontWeight = FontWeight.Bold, FontSize = 26, LineHeight = 30, Foreground = ShellRes.Brush("Rubric"), VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(menuButton, 1);
        mark.Children.Add(menuButton);
        var room = new StackPanel();
        room.Children.Add(new TextBlock { Text = m.RoomLabel, FontFamily = title, FontWeight = FontWeight.Bold, FontSize = 19, LineHeight = 22, Foreground = ShellRes.Brush("Ink") });
        if (m.RoomSubtitle is { } sub) room.Children.Add(new TextBlock { Text = sub, Classes = { "voice" }, FontSize = 13, LineHeight = 16 });
        var head = new StackPanel
        {
            Spacing = 10, Margin = new Thickness(0, 0, 0, 0),
            Children = { mark, room },
        };
        // the header's closing rule: ink, a light edge under it, then the soft rule (board: border-bottom + 0 1px #efe3c6, 0 2px rule)
        var header = new StackPanel
        {
            Children =
            {
                new Border { Padding = new Thickness(18, 14, 18, 12), Child = head },
                new Border { Height = 1, Background = ShellRes.Brush("Ink") },
                new Border { Height = 1, Background = new SolidColorBrush(Color.Parse("#efe3c6")) },
                new Border { Height = 1, Background = ShellRes.Brush("Rule") },
            },
        };

        var log = new BzCombatLog(m.Log, DockWidth - 36, framed: false, hint: "hover a row · hold for steps") { Margin = new Thickness(18, 12, 18, 0) };
        var footer = new Border
        {
            Padding = new Thickness(18, 8, 18, 12), BorderBrush = ShellRes.Brush("Rule"), BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new TextBlock { Text = "Newest at the bottom · scroll up for earlier rounds", Classes = { "tip-detail" }, FontSize = 13, LineHeight = 16 },
        };

        var col = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        Grid.SetRow(log, 1);
        Grid.SetRow(footer, 2);
        col.Children.Add(header); col.Children.Add(log); col.Children.Add(footer);
        return new Border
        {
            Width = DockWidth, VerticalAlignment = VerticalAlignment.Stretch,
            // board: ".bz-table.linen aside" washes the dock with rgba(150,126,92,.35) to .15 top to bottom over the linen (#cbb894), so it is tan, not paper
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse("#b8a480"), 0), new GradientStop(Color.Parse("#c3af8a"), 1) },
            },
            BorderBrush = ShellRes.Brush("Ink"), BorderThickness = new Thickness(1, 0, 0, 0),
            BoxShadow = BoxShadows.Parse("-6 0 18 0 #593C2814"),
            Child = new Grid
            {
                Children =
                {
                    new Border { IsHitTestVisible = false, Background = LinenTable.LoadNoise(), Opacity = 0.5 },
                    new Border { IsHitTestVisible = false, BoxShadow = BoxShadows.Parse("inset 0 0 40 0 #40783E1E") },   // the paper's darkened edge, over the patches
                    col,
                },
            },
        };
    }

    public CombatScreenModel Model { get; }
    public ICombatActions? Actions { get; }
    public BzTurnBar TurnBar { get; }
    public BzInitiativeBar? Initiative { get; }
    public BzCombatGrid GridControl { get; }

    /// <summary>The scale the controls are drawn at now: the player's UI scale, but no more than the window holds.</summary>
    public double UiScale => _scale;

    /// <summary>The prompt sits above the turn bar, centred over the map (board P2Targeting).</summary>
    private void PlaceTargets(BzTargetsPanel p)
    {
        _targetsWrap = Float(p, HorizontalAlignment.Center, VerticalAlignment.Bottom, new Thickness(0, 0, DockWidth, BarHeight + 6));
        if (_scaled.Count > 0 && _root.Bounds.Width > 0) Layout(_root.Bounds.Size);
    }

    /// <summary>Swaps the targets panel in place (the pointer resting on something out of reach changes its text without rebuilding the screen, which would reset the hover under the pointer). Does nothing when the screen has no panel.</summary>
    public void SetTargets(TargetsModel? m)
    {
        if (_targets is null || _targetsWrap is null || m is null) return;
        _targetsWrap.Child = _targets = new BzTargetsPanel(m, Actions);
    }

    /// <summary>Small zoom in, zoom out and centre buttons over the bottom left corner of the map.</summary>
    private StackPanel MapButtons()
    {
        return new StackPanel
        {
            Orientation = Orientation.Vertical, Spacing = 6,
            Children =
            {
                new BzMapButton("M12 5 V19 M5 12 H19", "Zoom in", () => ZoomBy(ZoomStep)),
                new BzMapButton("M5 12 H19", "Zoom out", () => ZoomBy(1 / ZoomStep)),
                new BzMapButton("M12 3 V8 M12 16 V21 M3 12 H8 M16 12 H21 M12 9.5 A2.5 2.5 0 1 0 12.01 9.5", "Centre the map (C)", Recenter),
            },
        };
    }

    /// <summary>Zoom range on top of the fitted size, and the tile size it may produce (px): small enough to still read, large enough to still fit a good part of the room.</summary>
    private const double ZoomStep = 1.1;
    private const double MinZoom = 0.7, MaxZoom = 1.8, MinTile = 24, MaxTile = 96;

    private void ZoomBy(double factor)
    {
        _pan.Zoom = Math.Clamp(_pan.Zoom * factor, MinZoom, MaxZoom);
        Layout(_root.Bounds.Size);
    }

    /// <summary>Puts the map back in the middle of the free space (key C).</summary>
    public void Recenter()
    {
        _pan.Reset();
        Layout(_root.Bounds.Size);
    }

    // -- layout: scale the controls, then size and place the map in the space they leave -------------------------------------------

    private void Layout(Size size)
    {
        if (size.Width <= 0 || size.Height <= 0) return;
        _scale = Math.Max(0.5, Math.Min(ViewSettings.UiScale, Math.Min(size.Width / DesignWidth, size.Height / DesignHeight)));
        foreach (var (wrap, m) in _scaled)
        {
            wrap.LayoutTransform = new ScaleTransform(_scale, _scale);
            wrap.Margin = new Thickness(m.Left * _scale, m.Top * _scale, m.Right * _scale, m.Bottom * _scale);
        }

        var grid = GridControl;
        double left = (PartyLeft + PartyWidth) * _scale, right = size.Width - DockWidth * _scale, top = StripBottom * _scale, bottom = size.Height - BarHeight * _scale;
        double cos = Math.Cos(grid.Tilt * Math.PI / 180), sin = Math.Sin(grid.Tilt * Math.PI / 180);
        int cols = grid.State?.Columns ?? 18, rows = grid.State?.Rows ?? 18;
        grid.TileSize = Math.Clamp(Math.Floor(Math.Min((right - left - 20) / cols, (bottom - top - 20) / (rows * cos + 0.45 * sin))), 32, 64);
        grid.TileSize = Math.Clamp(Math.Round(grid.TileSize * _pan.Zoom), MinTile, MaxTile);
        grid.Measure(Size.Infinity);
        var d = grid.DesiredSize;

        // limit the pan so a good part of the map stays in view (while dragging or bouncing back the pan may overshoot the limit)
        var (minX, maxX, minY, maxY) = PanLimits(size);
        if (_dragFrom is null && _bounce is null)
        {
            _pan.X = Math.Clamp(_pan.X, minX, maxX);
            _pan.Y = Math.Clamp(_pan.Y, minY, maxY);
        }
        double cx = (left + right) / 2 + _pan.X, cy = (top + bottom) / 2 + _pan.Y;
        double gx = Math.Round(cx - d.Width / 2), gy = Math.Round(cy - d.Height / 2);
        Canvas.SetLeft(grid, gx);
        Canvas.SetTop(grid, gy);
        _shade.Width = size.Width; _shade.Height = size.Height;
        // half a tile of plain floor-colour outside the wall, then the shade fades in (the board's blur is a quarter of a tile; a bit wider here)
        // the room and what sticks out of it at each exit, each kept clear for a fifth of a tile, then the shade fades in
        double tile = grid.TileSize, gap = tile * (BzRoomShade.FadeReach * 0.4 - 0.2);
        // one straight-edged rectangle: the room together with everything that sticks out of it at the exits
        var reach = new Rect(gx, gy, d.Width, d.Height);
        foreach (var x in grid.ExitBounds()) reach = reach.Union(new Rect(x.X + gx, x.Y + gy, x.Width, x.Height));
        var holes = new List<Rect> { reach.Inflate(gap) };
        _shade.CornerRadius = tile * 2;   // the corners of the one rectangle are rounded
        _shade.Set(holes, tile * 0.4);
    }

    /// <summary>The free area the map shows in: between the party panel and the dock, below the strip and above the turn bar.</summary>
    private (double Left, double Top, double Right, double Bottom) FreeArea(Size size) =>
        ((PartyLeft + PartyWidth) * _scale, StripBottom * _scale, size.Width - DockWidth * _scale, size.Height - BarHeight * _scale);

    /// <summary>The range of the pan: the map may leave the free area until only <see cref="KeepVisible"/> of its width and height is still inside it.</summary>
    private (double MinX, double MaxX, double MinY, double MaxY) PanLimits(Size size)
    {
        var (l, t, r, b) = FreeArea(size);
        var d = GridControl.DesiredSize;
        double keepW = Math.Min(d.Width * KeepVisible, (r - l) / 2), keepH = Math.Min(d.Height * KeepVisible, (b - t) / 2);
        // map centre = free centre + pan; its edge must stay at least keep inside the free area
        double rx = (r - l) / 2 + d.Width / 2 - keepW, ry = (b - t) / 2 + d.Height / 2 - keepH;
        return (-rx, rx, -ry, ry);
    }

    /// <summary>The part of the map (of its width and of its height) that must stay in the free area however far it is panned.</summary>
    private const double KeepVisible = 0.4;
    private const double RubberReach = 160;

    /// <summary>Soft limit: inside the range the value is as is; past it the map follows the pointer less and less (never more than <see cref="RubberReach"/> px past).</summary>
    private static double Rubber(double v, double min, double max)
    {
        double over = v < min ? min - v : v > max ? v - max : 0;
        if (over == 0) return v;
        double soft = RubberReach * (1 - 1 / (over * 0.6 / RubberReach + 1));
        return v < min ? min - soft : max + soft;
    }

    // -- panning: the left button dragged outside the room grid (hand cursor), or Ctrl and the left button or the middle button anywhere on the map ------

    private DispatcherTimer? _bounce;

    private bool OutsideGrid(PointerEventArgs e) => GridControl.SquareAt(e.GetPosition(GridControl)) is null;

    private void PanStart(object? sender, PointerPressedEventArgs e)
    {
        var p = e.GetCurrentPoint(_holder);
        bool left = p.Properties.IsLeftButtonPressed;
        bool grab = (left && (e.KeyModifiers.HasFlag(KeyModifiers.Control) || OutsideGrid(e))) || p.Properties.IsMiddleButtonPressed;
        if (!grab) return;
        StopBounce();
        _dragFrom = p.Position;
        _panFrom = (_pan.X, _pan.Y);
        e.Pointer.Capture(_holder);
        SetCursor(Hand);
        e.Handled = true;
    }

    private void PanMove(object? sender, PointerEventArgs e)
    {
        if (_dragFrom is not { } from)
        {
            // not dragging: the hand shows where a drag pans the map (anywhere but the squares)
            SetCursor(OutsideGrid(e) ? Hand : null);
            return;
        }
        var at = e.GetPosition(_holder);
        var (minX, maxX, minY, maxY) = PanLimits(_root.Bounds.Size);
        _pan.X = Rubber(_panFrom.X + at.X - from.X, minX, maxX);
        _pan.Y = Rubber(_panFrom.Y + at.Y - from.Y, minY, maxY);
        Layout(_root.Bounds.Size);
        e.Handled = true;
    }

    private void PanEnd(object? sender, PointerReleasedEventArgs e)
    {
        if (_dragFrom is null) return;
        _dragFrom = null;
        e.Pointer.Capture(null);
        SetCursor(OutsideGrid(e) ? Hand : null);
        e.Handled = true;
        StartBounce();
    }

    private static readonly Cursor Hand = new(StandardCursorType.Hand);

    private void SetCursor(Cursor? c)
    {
        _holder.Cursor = c;
        GridControl.Cursor = c;   // the grid would otherwise show the arrow over its own squares
    }

    /// <summary>Released past a limit: the map eases back to the limit.</summary>
    private void StartBounce()
    {
        var (minX, maxX, minY, maxY) = PanLimits(_root.Bounds.Size);
        double tx = Math.Clamp(_pan.X, minX, maxX), ty = Math.Clamp(_pan.Y, minY, maxY);
        if (tx == _pan.X && ty == _pan.Y) return;
        double fx = _pan.X, fy = _pan.Y;
        var started = DateTime.UtcNow;
        const double ms = 320;
        _bounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _bounce.Tick += (_, _) =>
        {
            double t = Math.Min(1, (DateTime.UtcNow - started).TotalMilliseconds / ms), k = 1 - Math.Pow(1 - t, 3);   // ease out
            _pan.X = fx + (tx - fx) * k;
            _pan.Y = fy + (ty - fy) * k;
            if (t >= 1) StopBounce();
            Layout(_root.Bounds.Size);
        };
        _bounce.Start();
    }

    private void StopBounce()
    {
        _bounce?.Stop();
        _bounce = null;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        StopBounce();
        base.OnDetachedFromVisualTree(e);
    }
}
