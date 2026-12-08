using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Ww.Blaze.Rules.Tests;

/// <summary>
/// The fights of <see cref="FightScenarios"/> with today's rules, played with every event recorded: some automatic, some in ask mode where a fixed
/// pattern takes or declines each prompt. Each line holds a hash of the whole event stream, so <c>golden/reactions.txt</c> pins down the order of
/// every roll, prompt and event across a pause (recorded with the thread engine before the step machine replaced it; <c>BLAZE_WRITE_REACTIONS=path</c> rewrites it).
/// </summary>
public class ReactionGoldenTests
{
    public const int Count = 900;

    public static string Play(int n) => Play(n, saveEvery: 0);

    /// <summary>Plays scenario <paramref name="n"/>. With <paramref name="saveEvery"/> above 0 the fight is saved, written to JSON, read back and restored into a new
    /// <see cref="Encounter"/> after every that many commands (and at the start), and play goes on in the restored one; the line must not change.</summary>
    public static string Play(int n, int saveEvery)
    {
        var (fight, _, _, setup) = FightScenarios.Build(n, recordEvents: true, currentRules: n % 2 == 1);
        int mode = n % 3;                               // 0 automatic, 1 ask and take all, 2 ask and decline some
        var reactions = mode > 0 ? HeroReactionMode.Ask : HeroReactionMode.Automatic;
        fight.HeroReactions = reactions;
        var events = new List<GameEvent>();
        int prompts = 0, declined = 0;
        for (int step = 0; !fight.IsOver; step++)
        {
            if (step > 20000) throw new InvalidOperationException("fight " + n + " does not end");
            if (saveEvery > 0 && step % saveEvery == 0)
            {
                var saved = JsonSerializer.Deserialize<FightState>(JsonSerializer.Serialize(fight.Save()))!;
                events.AddRange(fight.Events);
                var budget = setup.Surges is null ? null : new SurgeBudget();
                fight = Encounter.Restore(n, setup with { Surges = budget }, saved, recordEvents: true, reactions);
            }
            Command cmd;
            if (fight.PendingReaction is { } p)
            {
                prompts++;
                bool take = mode == 1 || (p.Id + n) % 3 != 0;
                if (!take) declined++;
                cmd = take ? new ReactCommand(p.Reactor, p.ReactionId) : new DeclineCommand();
            }
            else cmd = fight.BotCommand()!;
            var r = fight.Apply(cmd);
            if (!r.Ok) throw new InvalidOperationException($"fight {n}: {cmd} refused: {r.Refusal} {r.Detail}");
        }
        events.AddRange(fight.Events);
        using var sha = SHA256.Create();
        var sb = new StringBuilder();
        foreach (var e in events) sb.Append(e.GetType().Name).Append(JsonSerializer.Serialize(e, e.GetType())).Append('\n');
        var hash = Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())))[..24];
        var s = fight.RngState;
        return $"{n}|{mode}|{fight.FightOutcome}|{fight.Round}|{events.Count}|{prompts}/{declined}|{hash}|{s.S0:x16}{s.S1:x16}{s.S2:x16}{s.S3:x16}";
    }

    [Test]
    public async Task Event_streams_with_paused_reactions_match_the_recording()
    {
        var lines = ParallelEnumerable.Range(0, Count).AsOrdered().Select(n => Play(n)).ToList();
        if (Environment.GetEnvironmentVariable("BLAZE_WRITE_REACTIONS") is { Length: > 0 } path)
        {
            File.WriteAllLines(path, lines);
            return;
        }
        var golden = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "golden", "reactions.txt"));
        await Assert.That(lines.Count).IsEqualTo(golden.Length);
        for (int i = 0; i < golden.Length; i++)
            await Assert.That(golden[i] == lines[i]).IsTrue().Because($"fight {i} differs:\n  golden {golden[i]}\n  actual {lines[i]}");
    }
}
