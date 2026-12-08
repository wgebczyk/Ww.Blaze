using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace Ww.Blaze.Rules.Tests;

/// <summary>Mid-fight saves (review E1): a fight saved at any command, written to JSON and restored plays on exactly as the one that was never saved.</summary>
public class FightSaveTests
{
    private const int Fights = 300;

    private static string[] Golden() => File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "golden", "reactions.txt"));

    [Test]
    public async Task A_fight_saved_and_restored_after_every_command_plays_the_recorded_fight()
    {
        var golden = Golden();
        var lines = ParallelEnumerable.Range(0, Fights).AsOrdered().Select(n => ReactionGoldenTests.Play(n, saveEvery: 1)).ToList();
        for (int i = 0; i < lines.Count; i++)
            await Assert.That(lines[i] == golden[i]).IsTrue().Because($"fight {i} differs after restores:\n  golden {golden[i]}\n  actual {lines[i]}");
    }

    [Test]
    public async Task A_fight_saved_now_and_then_plays_the_recorded_fight()
    {
        var golden = Golden();
        var lines = ParallelEnumerable.Range(0, Fights).AsOrdered().Select(n => ReactionGoldenTests.Play(n, saveEvery: 7)).ToList();
        for (int i = 0; i < lines.Count; i++)
            await Assert.That(lines[i] == golden[i]).IsTrue().Because($"fight {i} differs after restores:\n  golden {golden[i]}\n  actual {lines[i]}");
    }

    [Test]
    public async Task Some_saves_wait_on_a_reaction_with_frames_on_the_stack()
    {
        int paused = 0;
        for (int n = 1; n < 60 && paused < 5; n += 3)
        {
            var (fight, _, _, _) = FightScenarios.Build(n, recordEvents: true, currentRules: true);
            fight.HeroReactions = HeroReactionMode.Ask;
            for (int step = 0; step < 2000 && !fight.IsOver; step++)
            {
                if (fight.PendingReaction is { } p)
                {
                    var state = fight.Save();
                    await Assert.That(state.Frames.Length > 0).IsTrue();
                    await Assert.That(state.Pending).IsEqualTo(p);
                    paused++;
                    fight.Apply(new ReactCommand(p.Reactor, p.ReactionId));
                }
                else fight.Apply(fight.BotCommand()!);
            }
        }
        await Assert.That(paused).IsGreaterThanOrEqualTo(5);
    }

    [Test]
    public async Task A_saved_state_is_plain_data_that_reads_back_equal()
    {
        var (fight, _, _, _) = FightScenarios.Build(4, recordEvents: true, currentRules: true);
        for (int i = 0; i < 25 && !fight.IsOver; i++) fight.Apply(fight.BotCommand()!);
        var json = JsonSerializer.Serialize(fight.Save());
        var again = JsonSerializer.Serialize(JsonSerializer.Deserialize<FightState>(json));
        await Assert.That(again).IsEqualTo(json);
    }
}
