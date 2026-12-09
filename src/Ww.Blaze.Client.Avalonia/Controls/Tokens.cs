using Avalonia;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>
/// The kit's type scale (UI review K2). Every font size a control sets is one of these. The theme styles use the same values.
/// A few drawn glyphs are sized to their shape rather than to the scale: hero and creature letter tiles (half the tile), the XP coin's
/// label, the unknown room's "?" on the floor map, map labels that scale with the zoom, and the "Blaze" logotype on the main menu.
/// </summary>
public static class TypeScale
{
    public const double Caption = 11;    // small caps captions, fine print
    public const double Small = 13;      // details, notes, tips
    public const double Body = 14;       // table rows, list text
    public const double Text = 15;       // running text
    public const double Lead = 16;       // names in rows, stat values
    public const double Button = 17;     // button labels, story body
    public const double Heading = 21;    // panel headings
    public const double Title = 23;      // card titles, screen headings
    public const double Display = 30;    // the screen title of a panel
    public const double Headline = 42;   // the one headline of a story screen, a dialog over the board, the gate boss
}

/// <summary>
/// The frame paddings (UI review K4): the room between a frame's lines and its content. <see cref="BzFrame"/> takes its level's default
/// (level 1 <see cref="Row"/>, level 2 <see cref="Panel"/>, level 3 <see cref="Dialog"/>); a frame names another token only when it is
/// a tighter row or a roomier page.
/// </summary>
public static class Space
{
    public static readonly Thickness Tight = new(8, 4);     // a chip, a name field, a compact row
    public static readonly Thickness Row = new(12, 8);      // level 1: a row, a tile, a fact
    public static readonly Thickness Roomy = new(18, 12);   // a level 1 block: a note, a result, a step
    public static readonly Thickness Panel = new(18, 16);   // level 2: a panel, a card
    public static readonly Thickness Wide = new(24, 22);    // a level 2 page column
    public static readonly Thickness Dialog = new(36, 30);  // level 3: a dialog over a screen
    public static readonly Thickness Story = new(44, 40);   // a level 3 story page

    public static Thickness ForLevel(int level) => level switch { 1 => Row, 2 => Panel, _ => Dialog };
}
