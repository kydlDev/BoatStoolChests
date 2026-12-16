// RestoreRuleTests.cs - unit tests of the admin restore rule (D-024): only empty chests are filled from the journal.

using BoatStoolChests.Features.StoolChests.Domain;

namespace BoatStoolChests.Tests.Unit;

[TestFixture]
public class RestoreRuleTests
{
    [Test]
    public void Restore_FillsOnlyEmptyChestsThatTheJournalKnows()
    {
        Assert.That(RestoreRule.Slots(new[] { 0, 5, 0, 0 }, new[] { 3, 7, 0, 2 }),
            Is.EqualTo(new[] { true, false, false, true }));
    }

    [Test]
    public void Restore_NeverOverwritesAChestWithItems()
    {
        Assert.That(RestoreRule.Slots(new[] { 1 }, new[] { 50 }), Is.EqualTo(new[] { false }));
    }

    [Test]
    public void Restore_ShorterJournalRestoresNothingBeyondIt()
    {
        Assert.That(RestoreRule.Slots(new[] { 0, 0 }, new[] { 4 }), Is.EqualTo(new[] { true, false }));
    }
}
