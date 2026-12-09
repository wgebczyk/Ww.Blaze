using Avalonia.Media;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>
/// The hero colours of the presenters are the bright ones of the old dark theme; on paper the Parchment kit uses darker pigments (gilt, lapis, verdigris and so on). Tokens on the board, the initiative bar and the turn bar
/// draw the pigment of a colour; any other colour is darkened to about the same depth.
/// </summary>
public static class Pigments
{
    private static readonly Dictionary<string, string> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        ["#e2b857"] = "#a8801f", ["#6fb0d6"] = "#2f4a7a", ["#7fc9a0"] = "#3f6b4e", ["#d98fc7"] = "#7a3a6f", ["#c9a27f"] = "#8a4a12", ["#9a8fe0"] = "#5b3f7a",
        ["#e8833a"] = "#8a4a12",
    };

    /// <summary>The hero colours, in party order (gilt, lapis, verdigris, plum, umber, violet). Never rubric: that is danger. Every screen takes a hero's colour from
    /// <see cref="Live.HeroView.Tint"/>, which reads this list.</summary>
    public static readonly IReadOnlyList<string> Heroes = ["#a8801f", "#2f4a7a", "#3f6b4e", "#7a3a6f", "#8a4a12", "#5b3f7a"];

    public static Color For(string hex)
    {
        if (Map.TryGetValue(hex, out var pigment)) return Color.Parse(pigment);
        if (Heroes.Contains(hex, StringComparer.OrdinalIgnoreCase)) return Color.Parse(hex);
        var c = Color.Parse(hex);
        return Color.FromRgb((byte)(c.R * 0.6), (byte)(c.G * 0.6), (byte)(c.B * 0.6));
    }
}

/// <summary>The badge colours of the power icons, one per rune category (board "Icon grammar"). Movement is light lapis so it does not read like Status
/// at badge size (canvas review 4); the kit's Movement rune colour stays lapis.</summary>
public static class PowerBadges
{
    public const string Status = "#5b3f7a";
    public const string ClassRider = "#7a5c12";   // Mark, ally buff
    public const string Movement = "#5a86bf";
    public const string Healing = "#3f6b4e";
    public const string Damage = "#9e2a1f";       // ongoing
    public const string Multi = "#8a4a12";        // multi-attack
    public const string Reaction = "#2b2118";     // the return tab of a reaction

    /// <summary>The icon's own colours: tile paper, the passive medallion's deeper paper, ink, the basic frame's softer ink, the encounter gilt, the selected
    /// glyph's gilt ink and the ink drawn on a badge.</summary>
    public static readonly Color Paper = Color.Parse("#efe3c6"), PassivePaper = Color.Parse("#e2d1aa"), Ink = Color.Parse("#2b2118"), Soft = Color.Parse("#5a4a38"),
        Gilt = Color.Parse("#a8801f"), GiltInk = Color.Parse("#7a5c12"), BadgeInk = Color.Parse("#f3e6c4");
}

/// <summary>
/// The kit's colours by name (UI review K3): every colour a control draws comes from here or from the theme resources, never from a hex literal in
/// the control. <see cref="Hex"/> holds the same values as text, for the models and tables that carry a colour as a string.
/// </summary>
public static class Palette
{
    public static class Hex
    {
        public const string Ink = "#2b2118";   // ink: text, rules, the primary button
        public const string InkSoft = "#5a4a38";   // secondary text
        public const string InkFaint = "#8a7b63";   // faint text and lines
        public const string InkDeep = "#24170c";   // the darkest ink of a reaction prompt
        public const string InkHover = "#3e3024";   // a primary button under the pointer
        public const string Black = "#1b1510";   // near-black for the creature token rim
        public const string Paper = "#efe3c6";   // the kit paper
        public const string PaperDeep = "#e4d3ab";   // raised paper
        public const string PaperFaded = "#ddd3bd";   // locked paper
        public const string PaperLight = "#f7ecd2";   // light paper on dark tokens
        public const string Table = "#cbb894";   // the linen table
        public const string Room = "#e8dbbb";   // the ground behind the dungeon and fight maps
        public const string Hairline = "#b5a583";   // hairline rules
        public const string Disabled = "#7d6f5a";   // disabled text
        public const string DashedEdge = "#9a8b72";   // a dashed, unavailable edge
        public const string ButtonInner = "#6b5a45";   // the inner rule of a button
        public const string Rubric = "#9e2a1f";   // danger, the rubric red
        public const string RubricHover = "#b33427";   // a danger button under the pointer
        public const string Gilt = "#a8801f";   // gilt
        public const string GiltInk = "#7a5c12";   // gilt ink
        public const string GiltDeep = "#7a5410";   // the outer line of a current level 2 frame
        public const string GiltBright = "#e2b857";   // bright gilt
        public const string GiltGlow = "#c99628";   // the glow of a chosen room
        public const string GiltWash = "#e9dab4";   // the wash under a cut-XP chip
        public const string CoinPaper = "#f3e3b3";   // the paper of the XP coin
        public const string XpFill = "#e8cf8c";   // XP bar fill
        public const string XpStripe = "#d6b25c";   // XP bar stripe
        public const string Lapis = "#2f4a7a";   // lapis
        public const string Verdigris = "#3f6b4e";   // verdigris
        public const string Umber = "#8a4a12";   // umber
        public const string Violet = "#5b3f7a";   // violet
        public const string Plum = "#7a3a6f";   // plum
        public const string NoteInk = "#3a2a14";   // the wash of a neutral note
        public const string Scrim = "#0a0705";   // the dimming behind a dialog
        public const string BadgeInk = "#f3e6c4";   // pale ink on a dark badge or token
        public const string FloorPaper = "#f1e6cb";   // map floor
        public const string Rubble = "#e9d9b0";   // rubble and door ground
        public const string Pebble = "#c9b285";   // pebbles
        public const string WallTop = "#cdbb93";   // the top of a wall
        public const string WallFaceTop = "#b39f72";   // a wall face, top of its gradient
        public const string WallFaceBottom = "#7d6a46";   // a wall face, bottom of its gradient
        public const string Ledge = "#9c8358";   // a ledge
        public const string FloorChip = "#dfcda4";   // a chip in a floor tile
        public const string Stain = "#96682f";   // a stain on a floor tile
        public const string RubbleDark = "#5a4d3f";   // dark rubble stone
        public const string RubbleMid = "#7a6a57";   // mid rubble stone
        public const string RubbleShade = "#6b5c4b";   // shaded rubble stone
        public const string TokenSide = "#b9a67a";   // the side of a resting token
        public const string NoSightInk = "#6d604c";   // the 'no line of sight' label
        public const string DockShadeTop = "#b8a480";   // the dock's shadow, top
        public const string DockShadeBottom = "#c3af8a";   // the dock's shadow, bottom
        public const string ChipSpent = "#a89a80";   // a spent action chip
        public const string NoHero = "#6a5d4b";   // the turn bar with no hero
        public const string BossDark = "#2e2614";   // a boss card's dark ground
        public const string CreatureDark = "#242019";   // a creature card's dark ground
        public const string StatusRed = "#e0604f";   // the Weakened status
        public const string StatusOrange = "#e8833a";   // the Marked status, and an old bright hero colour
        public const string StatusCyan = "#5fb8cf";   // Slowed and Immobilized
        public const string StatusViolet = "#c58ae0";   // Dominated
        public const string StatusGrey = "#b3a690";   // Blinded
        public const string BrightLapis = "#6fb0d6";   // an old bright hero colour (lapis)
        public const string BrightVerdigris = "#7fc9a0";   // an old bright hero colour (verdigris)
        public const string Approach = "#3f8c5a";   // the green of a reachable approach square
        public const string ApproachEdge = "#24603a";   // the edge of the chosen approach square
        public const string RubbleWash = "#5a3e1e";   // the brown wash of rubble
        public const string FrameShade = "#462d14";   // the shadow of a frame
        public const string FrameWarm = "#78521e";   // the warm shadow of a current frame
        public const string GlowGold = "#d6a028";   // the glow of a current frame
        public const string GlowBright = "#e2aa28";   // the bright glow of a hot frame
        public const string FrameGilt = "#c9962a";   // the gilt line of a frame
        public const string Shadow = "#000000";   // a plain shadow
        public const string White = "#ffffff";   // a plain highlight
        public const string Highlight = "#fffaeb";   // a warm highlight
        public const string LinenDark = "#3c2616";   // a dark linen stain
        public const string LinenLight = "#966437";   // a light linen stain
        public const string LinenMid = "#5f3e23";   // a mid linen stain
        public const string LinenWarm = "#6e4828";   // a warm linen stain
        public const string LinenDeep = "#463019";   // a deep linen stain
    }

    public static readonly Color Ink = Color.Parse(Hex.Ink);
    public static readonly Color InkSoft = Color.Parse(Hex.InkSoft);
    public static readonly Color InkFaint = Color.Parse(Hex.InkFaint);
    public static readonly Color InkDeep = Color.Parse(Hex.InkDeep);
    public static readonly Color InkHover = Color.Parse(Hex.InkHover);
    public static readonly Color Black = Color.Parse(Hex.Black);
    public static readonly Color Paper = Color.Parse(Hex.Paper);
    public static readonly Color PaperDeep = Color.Parse(Hex.PaperDeep);
    public static readonly Color PaperFaded = Color.Parse(Hex.PaperFaded);
    public static readonly Color PaperLight = Color.Parse(Hex.PaperLight);
    public static readonly Color Table = Color.Parse(Hex.Table);
    public static readonly Color Room = Color.Parse(Hex.Room);
    public static readonly Color Hairline = Color.Parse(Hex.Hairline);
    public static readonly Color Disabled = Color.Parse(Hex.Disabled);
    public static readonly Color DashedEdge = Color.Parse(Hex.DashedEdge);
    public static readonly Color ButtonInner = Color.Parse(Hex.ButtonInner);
    public static readonly Color Rubric = Color.Parse(Hex.Rubric);
    public static readonly Color RubricHover = Color.Parse(Hex.RubricHover);
    public static readonly Color Gilt = Color.Parse(Hex.Gilt);
    public static readonly Color GiltInk = Color.Parse(Hex.GiltInk);
    public static readonly Color GiltDeep = Color.Parse(Hex.GiltDeep);
    public static readonly Color GiltBright = Color.Parse(Hex.GiltBright);
    public static readonly Color GiltGlow = Color.Parse(Hex.GiltGlow);
    public static readonly Color GiltWash = Color.Parse(Hex.GiltWash);
    public static readonly Color CoinPaper = Color.Parse(Hex.CoinPaper);
    public static readonly Color XpFill = Color.Parse(Hex.XpFill);
    public static readonly Color XpStripe = Color.Parse(Hex.XpStripe);
    public static readonly Color Lapis = Color.Parse(Hex.Lapis);
    public static readonly Color Verdigris = Color.Parse(Hex.Verdigris);
    public static readonly Color Umber = Color.Parse(Hex.Umber);
    public static readonly Color Violet = Color.Parse(Hex.Violet);
    public static readonly Color Plum = Color.Parse(Hex.Plum);
    public static readonly Color NoteInk = Color.Parse(Hex.NoteInk);
    public static readonly Color Scrim = Color.Parse(Hex.Scrim);
    public static readonly Color BadgeInk = Color.Parse(Hex.BadgeInk);
    public static readonly Color FloorPaper = Color.Parse(Hex.FloorPaper);
    public static readonly Color Rubble = Color.Parse(Hex.Rubble);
    public static readonly Color Pebble = Color.Parse(Hex.Pebble);
    public static readonly Color WallTop = Color.Parse(Hex.WallTop);
    public static readonly Color WallFaceTop = Color.Parse(Hex.WallFaceTop);
    public static readonly Color WallFaceBottom = Color.Parse(Hex.WallFaceBottom);
    public static readonly Color Ledge = Color.Parse(Hex.Ledge);
    public static readonly Color FloorChip = Color.Parse(Hex.FloorChip);
    public static readonly Color Stain = Color.Parse(Hex.Stain);
    public static readonly Color RubbleDark = Color.Parse(Hex.RubbleDark);
    public static readonly Color RubbleMid = Color.Parse(Hex.RubbleMid);
    public static readonly Color RubbleShade = Color.Parse(Hex.RubbleShade);
    public static readonly Color TokenSide = Color.Parse(Hex.TokenSide);
    public static readonly Color NoSightInk = Color.Parse(Hex.NoSightInk);
    public static readonly Color DockShadeTop = Color.Parse(Hex.DockShadeTop);
    public static readonly Color DockShadeBottom = Color.Parse(Hex.DockShadeBottom);
    public static readonly Color ChipSpent = Color.Parse(Hex.ChipSpent);
    public static readonly Color NoHero = Color.Parse(Hex.NoHero);
    public static readonly Color BossDark = Color.Parse(Hex.BossDark);
    public static readonly Color CreatureDark = Color.Parse(Hex.CreatureDark);
    public static readonly Color StatusRed = Color.Parse(Hex.StatusRed);
    public static readonly Color StatusOrange = Color.Parse(Hex.StatusOrange);
    public static readonly Color StatusCyan = Color.Parse(Hex.StatusCyan);
    public static readonly Color StatusViolet = Color.Parse(Hex.StatusViolet);
    public static readonly Color StatusGrey = Color.Parse(Hex.StatusGrey);
    public static readonly Color BrightLapis = Color.Parse(Hex.BrightLapis);
    public static readonly Color BrightVerdigris = Color.Parse(Hex.BrightVerdigris);
    public static readonly Color Approach = Color.Parse(Hex.Approach);
    public static readonly Color ApproachEdge = Color.Parse(Hex.ApproachEdge);
    public static readonly Color RubbleWash = Color.Parse(Hex.RubbleWash);
    public static readonly Color FrameShade = Color.Parse(Hex.FrameShade);
    public static readonly Color FrameWarm = Color.Parse(Hex.FrameWarm);
    public static readonly Color GlowGold = Color.Parse(Hex.GlowGold);
    public static readonly Color GlowBright = Color.Parse(Hex.GlowBright);
    public static readonly Color FrameGilt = Color.Parse(Hex.FrameGilt);
    public static readonly Color Shadow = Color.Parse(Hex.Shadow);
    public static readonly Color White = Color.Parse(Hex.White);
    public static readonly Color Highlight = Color.Parse(Hex.Highlight);
    public static readonly Color LinenDark = Color.Parse(Hex.LinenDark);
    public static readonly Color LinenLight = Color.Parse(Hex.LinenLight);
    public static readonly Color LinenMid = Color.Parse(Hex.LinenMid);
    public static readonly Color LinenWarm = Color.Parse(Hex.LinenWarm);
    public static readonly Color LinenDeep = Color.Parse(Hex.LinenDeep);

    /// <summary>A palette colour with an alpha of its own (0–255), for washes, glows and shadows.</summary>
    public static Color Alpha(Color c, byte alpha) => Color.FromArgb(alpha, c.R, c.G, c.B);
}
