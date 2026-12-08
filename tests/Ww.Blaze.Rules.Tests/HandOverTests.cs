namespace Ww.Blaze.Rules.Tests;

public class HandOverTests
{
    [Test]
    public async Task An_engine_that_does_not_answer_in_time_fails_the_fight_instead_of_hanging()
    {
        var (party, cfg) = DungeonStateTests.Setup(5);
        var fight = new Encounter(party, party, new Rng(1), cfg.Rules) { HeroReactions = HeroReactionMode.Ask, HandOverTimeout = TimeSpan.Zero };
        Assert.Throws<InvalidOperationException>(() => _ = fight.PendingReaction);
        await Assert.That(fight.Failed).IsTrue();
        fight.Dispose();
    }
}
