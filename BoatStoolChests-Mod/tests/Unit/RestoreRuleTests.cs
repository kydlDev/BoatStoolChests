// RestoreRuleTests.cs - unit tests of the restore rule (D-025): only items lost without a chest window come back.

using System.Collections.Generic;
using BoatStoolChests.Features.StoolChests.Domain;

namespace BoatStoolChests.Tests.Unit;

[TestFixture]
public class RestoreRuleTests
{
    private static Dictionary<string, int> Kinds(params (string Kind, int Count)[] kinds)
    {
        var map = new Dictionary<string, int>();
        foreach ((string kind, int count) in kinds)
        {
            map[kind] = count;
        }

        return map;
    }

    [Test]
    public void Restore_AChestThatLostItemsIsRestorable()
    {
        Assert.That(RestoreRule.IsRestorable(Kinds(), Kinds(("Wood", 7))), Is.True);
        Assert.That(RestoreRule.IsRestorable(Kinds(("Wood", 2)), Kinds(("Wood", 7), ("Stone", 3))), Is.True);
    }

    [Test]
    public void Restore_AChestThatMatchesItsJournalRowIsNot()
    {
        Assert.That(RestoreRule.IsRestorable(Kinds(("Wood", 7)), Kinds(("Wood", 7))), Is.False);
        Assert.That(RestoreRule.IsRestorable(Kinds(), Kinds()), Is.False);
    }

    [Test]
    public void Restore_AChestHoldingSomethingTheRowDoesNotHaveIsNot()
    {
        Assert.That(RestoreRule.IsRestorable(Kinds(("Resin", 1)), Kinds(("Wood", 7))), Is.False);
        Assert.That(RestoreRule.IsRestorable(Kinds(("Wood", 9)), Kinds(("Wood", 7))), Is.False);
    }

    [Test]
    public void Restore_AKindStillCompleteDoesNotHideAnotherThatWasLost()
    {
        Assert.That(RestoreRule.IsRestorable(Kinds(("Wood", 7)), Kinds(("Wood", 7), ("Stone", 3))), Is.True);
    }

    [Test]
    public void Restore_OneUnknownKindAmongKnownOnesStopsIt()
    {
        Assert.That(RestoreRule.IsRestorable(Kinds(("Wood", 2), ("Resin", 1)), Kinds(("Wood", 7))), Is.False);
    }
}
