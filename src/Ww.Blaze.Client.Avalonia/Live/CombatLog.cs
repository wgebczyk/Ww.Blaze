using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Avalonia.Text;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>
/// The fight's log (review 2026-12-07, C6): each event the playback steps through becomes a row, or is folded into the row of the attack it belongs to
/// (the roll, its damage and what followed are one row, with the steps in the long hover). Rounds get a divider; the kills' XP hangs under the row of the kill.
/// </summary>
public sealed class CombatLog
{
    private const int MaxKept = 200;

    private readonly Func<string, string> _attackName, _reactionName;
    private readonly List<LogRowModel> _rows = [];
    private int _id;
    private LogAction? _cur;
    private string? _lastPower;
    private int _lastPowerUnit = -1;
    private readonly Dictionary<int, XpShareDto> _fightXp = [];   // what each hero has from this fight's kills so far

    /// <param name="attackName">The shown name of a power, from its attack id.</param>
    /// <param name="reactionName">The shown name of a passive or a reaction, from its id.</param>
    public CombatLog(Func<string, string> attackName, Func<string, string> reactionName)
    {
        _attackName = attackName;
        _reactionName = reactionName;
    }

    /// <summary>The round of the last round divider (the log's heading).</summary>
    public int Round { get; private set; } = 1;

    public IReadOnlyList<LogRowModel> Rows => _rows;

    /// <summary>A new fight: no rows, no XP.</summary>
    public void Clear()
    {
        _rows.Clear();
        _fightXp.Clear();
        _cur = null;
    }

    /// <summary>One action in the log: the attack, what it did and what followed are one row, with the steps in the long hover.</summary>
    private sealed class LogAction
    {
        public int Index, Target;
        public string Who = "", Power = "", Attack = "", Damage = "";
        public readonly List<string> Then = [];
        public bool Hit, Crit, HasDamage, Mine;
        public int Total, HpAfter;
        public string Id = "", Who2 = "";
        public XpLogModel? Xp;
    }

    private static string NameOf(CombatState st, int? id) => CombatPresenter.NameOf(st, id);

    private void Add(LogRowModel row)
    {
        _rows.Add(row);
        if (_rows.Count > MaxKept)
        {
            _rows.RemoveAt(0);
            if (_cur is not null) _cur.Index--;
        }
    }

    /// <summary>A new round does not clear the log: a divider row marks where it starts.</summary>
    private void RoundDivider(int round) => Add(new LogRowModel($"Round {round}", "", LogTone.Note, "live.log.round", null, true));

    private void Row(string text, string result, LogTone tone, string tip, string? detail = null, string? power = null)
    {
        _cur = null;
        string id = "live.log." + (++_id);
        UiStrings.Set(id + ".tip", tip);
        if (detail is not null) UiStrings.Set(id + ".detail", detail);
        Add(new LogRowModel(text, result, tone, id, power));
    }

    /// <summary>Records a once-per-turn Perception check (d20 + Mind vs DC) in the D&amp;D-style combat log.</summary>
    public void AddPerception(string actorName, string enemyName, bool passed, int roll, int bonus, int dc, string? label = null, string? successEffect = null, string? failEffect = null)
    {
        int total = roll + bonus;
        string sign = bonus >= 0 ? "+" : "-";
        string outcome = passed ? "success" : "failed";
        string breakdown = $"d20 ({roll}) {sign} {Math.Abs(bonus)} = {total} vs DC {dc}";
        string kind = label is null ? "Perception" : $"Perception ({label})";
        string tip = $"{actorName} · {kind} check {outcome}\n{breakdown}";
        string detail = $"Check   {kind} ({breakdown})\nEffect   {(passed ? (successEffect ?? $"{enemyName} movement range revealed") : (failEffect ?? "Cannot read enemy movement this turn"))}";
        Row($"{actorName} · {kind} → {enemyName}", $"{outcome}, {total} vs {dc}", passed ? LogTone.Good : LogTone.Miss, tip, detail);
    }

    private void Commit(LogAction a)
    {
        var tone = !a.Hit ? LogTone.Miss : a.Mine ? LogTone.Good : LogTone.Hurt;
        var result = !a.Hit ? "miss" : a.HasDamage ? (a.Crit ? $"critical, {a.Total}" : $"hit, {a.Total}") : (a.Crit ? "critical hit" : "hit");
        if (a.Then.Count > 0 && a.Hit) result += " · " + string.Join(", ", a.Then.Select(t => t.Split(':')[0].ToLowerInvariant()).Take(2));
        var tip = !a.Hit ? $"{a.Attack} Missed."
            : a.HasDamage ? $"Hit for {a.Total}. {a.Who2} is at {a.HpAfter}." : "Hit.";
        UiStrings.Set(a.Id + ".tip", $"{a.Who} → {a.Who2}{(a.Power.Length > 0 ? " · " + a.Power : "")}\n" + tip);   // the board's tip: a title line, then the outcome
        // Steps of the long hover: the roll, the damage, and an optional third row for what followed.
        var steps = new List<string> { "Attack   " + a.Attack };
        if (a.HasDamage) steps.Add("Damage   " + a.Damage);
        if (a.Then.Count > 0) steps.Add("Then   " + string.Join("; ", a.Then));
        UiStrings.Set(a.Id + ".detail", string.Join("\n", steps));
        _rows[a.Index] = new LogRowModel($"{a.Who} → {a.Who2}", result, tone, a.Id, a.Power, Xp: a.Xp);
    }

    /// <summary>The XP hangs under the row of the kill; holding the row lists who shared it.</summary>
    private void Share(XpSharedEvent x, CombatState st)
    {
        foreach (var s in x.Shares) _fightXp[s.Hero] = s with { Xp = s.Xp + (_fightXp.TryGetValue(s.Hero, out var had) ? had.Xp : 0) };
        if (x.Shares.Count == 0 || _rows.Count == 0) return;
        var line = XpLine(x.Shares, st);
        var cut = x.Shares.Where(s => s.Rate != "full").ToList();
        var detail = new List<string> { $"Kill   {NameOf(st, x.Monster)}, worth {x.Worth} XP" };
        var whole = x.Shares.Where(s => s.Rate == "full").ToList();
        if (whole.Count > 0) detail.Add($"Share   {string.Join(", ", whole.Select(s => NameOf(st, s.Hero)))}: +{whole.Max(s => s.Xp)} each");
        detail.AddRange(cut.Select(s => $"Cut   {NameOf(st, s.Hero)}, {XpKit.Why(XpKit.Rate(s.Rate))}, about {s.Percent}%: +{s.Xp}"));

        int at = _cur is { } cur && cur.Target == x.Monster ? cur.Index : _rows.Count - 1;
        if (_cur is { } mine && mine.Target == x.Monster) { mine.Xp = line; Commit(mine); }
        else _rows[at] = _rows[at] with { Xp = line };
        string id = _rows[at].HoverId + ".detail";
        UiStrings.Set(id, string.Join("\n", (UiStrings.Has(id) ? new[] { UiStrings.Get(id) } : []).Concat(detail)));
    }

    /// <summary>The XP of a kill or a fight in one line (board XpRoom): the full share, then each cut share by the hero's short name, "+12 XP · Brann +5".
    /// Everyone on the same share is one number, "+12 XP" (the coin marks it cut). Cut shares with no full share to lead: "XP · Brann +5, Kess +7".</summary>
    private static XpLogModel XpLine(IReadOnlyCollection<XpShareDto> shares, CombatState st)
    {
        var whole = shares.Where(s => s.Rate == "full").ToList();
        var cut = shares.Where(s => s.Rate != "full").ToList();
        var rate = cut.Count == 0 ? XpRateKind.Full : XpKit.Rate(cut[0].Rate);
        if (shares.Select(s => s.Xp).Distinct().Count() == 1) return new XpLogModel($"+{shares.First().Xp} XP", rate);
        string lead = whole.Count > 0 ? $"+{whole.Max(s => s.Xp)} XP" : "XP";
        string text = cut.Count == 0 ? lead : $"{lead} · {string.Join(", ", cut.Select(s => $"{Short(st, s.Hero)} +{s.Xp}"))}";
        return new XpLogModel(text, rate);
    }

    /// <summary>Why the shares of a fight were cut, under its summary: "Brann too strong, about 40%", or "All too strong, about 10%" when it is everyone's reason.</summary>
    private static string? CutReasons(IReadOnlyCollection<XpShareDto> shares, CombatState st)
    {
        var cut = shares.Where(s => s.Rate != "full").ToList();
        if (cut.Count == 0) return null;
        string Why(XpShareDto s) => $"{XpKit.Why(XpKit.Rate(s.Rate))}, about {s.Percent}%";
        if (cut.Count == shares.Count && cut.Select(Why).Distinct().Count() == 1) return $"All {Why(cut[0])}";
        return string.Join("; ", cut.Select(s => $"{Short(st, s.Hero)} {Why(s)}"));
    }

    private static string Short(CombatState st, int hero) => NameOf(st, hero).Split(' ').Last();

    /// <summary>One row ends the fight: what the kills gave, and who got less.</summary>
    private void Summarise(FightEndedEvent f, CombatState st)
    {
        _cur = null;
        if (_fightXp.Count == 0) return;
        var shares = _fightXp.Values.ToList();
        // the numbers are on the summary line; under it only why shares were cut
        var line = XpLine(shares, st) with { Summary = f.Outcome == "HeroesWin" ? "Fight won" : "Fight over", CutLine = CutReasons(shares, st) };
        Add(new LogRowModel("", "", LogTone.Note, "live.log.xp", Xp: line));
        _fightXp.Clear();
    }

    private static string Sum(IReadOnlyList<PartDto> parts) => string.Join(" ", parts.Select((p, i) => (i > 0 && p.Value >= 0 ? "+" : "") + p.Value + " " + p.Source));

    /// <summary>The playback stepped through an event (the state is already moved on by it).</summary>
    public void Played(EventMessage e, CombatState st)
    {
        switch (e)
        {
            case RoundStartedEvent r: Round = r.Round; _cur = null; if (r.Round > 1) RoundDivider(r.Round); break;
            case PowerUsedEvent p:
                _lastPower = _attackName(p.AttackId); _lastPowerUnit = p.Unit; _cur = null;
                if (p.Targets.Count == 0)
                    Row(NameOf(st, p.Unit), "used", LogTone.Note, $"{NameOf(st, p.Unit)} uses {_lastPower}.", power: _lastPower);
                break;
            case AttackRolledEvent a:
            {
                var cur = new LogAction
                {
                    Who = NameOf(st, a.Unit), Who2 = NameOf(st, a.Target), Target = a.Target, Power = a.Unit == _lastPowerUnit ? _lastPower ?? "" : "", Mine = st.Unit(a.Unit).IsHero,
                    Hit = a.Hit, Crit = a.Crit,
                    Attack = $"d20 {a.D20} + {a.AttackBonus} = {a.D20 + a.AttackBonus} vs {a.DefenseKind} {a.Defense}, {(a.Crit ? "critical hit" : a.Hit ? "hit" : "miss")}{(a.Note is null ? "" : " (" + a.Note + ")")}",
                };
                cur.Id = "live.log." + (++_id);
                cur.Index = _rows.Count;
                _cur = cur;
                Add(new LogRowModel("", "", LogTone.Note, cur.Id));
                Commit(cur);
                break;
            }
            case DamageDealtEvent d when _cur is { HasDamage: false } cur && cur.Target == d.Target && d.Cause is not "ongoing":
                cur.HasDamage = true; cur.Total = d.Total; cur.HpAfter = d.HpAfter;
                cur.Damage = $"{Sum(d.Parts)}{(d.Resisted > 0 ? $", resisted {d.Resisted}" : "")} = {d.Total}";
                Commit(cur);
                break;
            case DamageDealtEvent d:
                bool hurtHero = st.Unit(d.Target).IsHero;
                Row(NameOf(st, d.Target), $"takes {d.Total}", hurtHero ? LogTone.Hurt : LogTone.Good, $"{d.Total} damage ({d.Cause}); {d.HpAfter} HP left.",
                    "Damage   " + Sum(d.Parts) + (d.Resisted > 0 ? $", resisted {d.Resisted}" : ""), d.Cause);
                break;
            case StatusAppliedEvent s when _cur is { } cur && cur.Target == s.Unit:
                cur.Then.Add($"{s.Status}: {NameOf(st, s.Unit)} is {s.Status.ToLowerInvariant()}");
                Commit(cur);
                break;
            case UnitDownedEvent d when _cur is { } cur && cur.Target == d.Unit:
                cur.Then.Add($"Down: {NameOf(st, d.Unit)} is down");
                Commit(cur);
                break;
            case XpSharedEvent x: Share(x, st); break;
            case FightEndedEvent f: Summarise(f, st); break;
            case HealedEvent h: Row(NameOf(st, h.Unit), $"heals {h.Amount}", LogTone.Good, $"{NameOf(st, h.Unit)} heals {h.Amount} ({h.Cause}); {h.HpAfter} HP."); break;
            case SurgeUsedEvent s: Row(NameOf(st, s.Unit), $"surge +{s.Amount}", LogTone.Good, $"{NameOf(st, s.Unit)} uses a surge; {s.PoolLeft} left in the pool.", power: "surge"); break;
            case UnitDownedEvent d: Row(NameOf(st, d.Unit), "is down", st.Unit(d.Unit).IsHero ? LogTone.Hurt : LogTone.Good, $"{NameOf(st, d.Unit)} is down."); break;
            case StatusAppliedEvent s: Row(NameOf(st, s.Unit), s.Status, LogTone.Note, $"{NameOf(st, s.Unit)} is {s.Status}."); break;
            case StatusEndedEvent s: Row(NameOf(st, s.Unit), s.Status + " ends", LogTone.Good, s.Roll is { } roll ? $"Saving throw {roll}: {s.Status} ends." : $"{s.Status} ran out.", power: "save"); break;
            case TurnSkippedEvent t: Row(NameOf(st, t.Unit), "loses the turn", LogTone.Note, $"{NameOf(st, t.Unit)} loses the turn ({t.Reason})."); break;
            case PerceptionCheckedEvent p:
                AddPerception(NameOf(st, p.Unit), NameOf(st, p.Target), p.Passed, p.Roll, p.Bonus, p.Dc, p.Kind,
                    p.Kind == "attacks" ? $"{NameOf(st, p.Target)} attack types revealed" : $"{NameOf(st, p.Target)} movement range revealed",
                    p.Kind == "attacks" ? "Cannot read enemy attack types yet" : "Cannot read enemy movement yet");
                break;
            case ReactionAnsweredEvent r:
                Row(NameOf(st, r.Reactor), r.Taken ? "reacts" : "passes", LogTone.Note, r.Taken ? $"{NameOf(st, r.Reactor)} uses {_reactionName(r.ReactionId)}." : $"{NameOf(st, r.Reactor)} does not react.", power: r.Taken ? _reactionName(r.ReactionId) : null);
                break;
        }
    }
}
