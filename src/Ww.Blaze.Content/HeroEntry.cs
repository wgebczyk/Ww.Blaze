namespace Ww.Blaze.Content;

/// <summary>
/// One hero of a party as it is chosen and saved: <c>class:race:aura:might-agility-mind:name</c>, where everything after the class may be left out.
/// This is the only place that takes the text apart or puts it together.
/// </summary>
/// <param name="Attributes">"5-2-2", or null; whether they fit a level is the rules' question.</param>
public sealed record HeroEntry(string Class, string? Race = null, AuraSide Aura = AuraSide.Ally, string? Attributes = null, string? Name = null)
{
    public static HeroEntry Parse(string text)
    {
        var parts = text.Split(':', StringSplitOptions.TrimEntries);
        string? Part(int i) => parts.Length > i && parts[i].Length > 0 ? parts[i] : null;
        return new HeroEntry(parts[0], Part(1), Part(2) is { } side ? Enum.Parse<AuraSide>(side, ignoreCase: true) : AuraSide.Ally, Part(3), Part(4));
    }

    public override string ToString() => Name is null && Attributes is null
        ? Race is null ? Class : $"{Class}:{Race}:{Aura}"
        : $"{Class}:{Race}:{Aura}:{Attributes}:{Name}";
}
