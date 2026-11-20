using Xunit;

namespace Ww.Blaze.Rules.Tests;

public class FightGoldenTests
{
    public const int Count = 2400;

    [Fact]
    public void Fights_match_the_recorded_single_loop_engine()
    {
        var lines = FightScenarios.Lines(Count).ToList();
        if (Environment.GetEnvironmentVariable("BLAZE_WRITE_GOLDEN") is { Length: > 0 } path)
        {
            File.WriteAllLines(path, lines);
            return;
        }
        var golden = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "golden", "fights.txt"));
        Assert.Equal(golden.Length, lines.Count);
        for (int i = 0; i < golden.Length; i++)
            Assert.True(golden[i] == lines[i], $"fight {i} differs:\n  golden {golden[i]}\n  actual {lines[i]}");
    }
}
