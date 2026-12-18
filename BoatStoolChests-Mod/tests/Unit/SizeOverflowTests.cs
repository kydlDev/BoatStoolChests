// SizeOverflowTests.cs - unit tests of the rule that finds the stacks a smaller chest has no cell for (D-040).

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;

namespace BoatStoolChests.Tests.Unit;

[TestFixture]
public class SizeOverflowTests
{
    private static List<RepackItem> Stacks(int count)
    {
        // different prefabs never merge, so one stack each
        return Enumerable.Range(0, count).Select(i => new RepackItem("Item" + i, 1, 1, 0, 1)).ToList();
    }

    [Test]
    public void Beyond_NothingWhenEverythingFits()
    {
        Assert.That(SizeOverflow.Beyond(Stacks(10), 5, 2), Is.Empty);
    }

    [Test]
    public void Beyond_NothingForAnEmptyChest()
    {
        Assert.That(SizeOverflow.Beyond(Stacks(0), 5, 2), Is.Empty);
    }

    [Test]
    public void Beyond_TheStacksAfterTheLastCell()
    {
        // a full 8x10 chest (80 stacks) that shrinks to 5x2 (10 cells): 70 stacks have no cell
        List<RepackPlace> beyond = SizeOverflow.Beyond(Stacks(80), 5, 2);
        Assert.That(beyond.Count, Is.EqualTo(70));
        Assert.That(beyond[0].Source, Is.EqualTo(10), "the first stack that did not fit");
    }

    [Test]
    public void Beyond_StacksOfOneKindAreMergedFirst()
    {
        // 30 stacks of 1 wood (stackable up to 50) are one stack: they all fit
        var wood = Enumerable.Range(0, 30).Select(_ => new RepackItem("Wood", 1, 1, 0, 50)).ToList();
        Assert.That(SizeOverflow.Beyond(wood, 5, 2), Is.Empty);
    }

    [TestCase(12, 2, true, 8)] // a mod made the boat chest wider: followed up to 8 columns
    [TestCase(12, 2, false, 5)] // Karve, not following: the minimum of 5
    [TestCase(12, 6, false, 6)] // Longship
    [TestCase(12, 8, false, 8)] // Ashlands longship
    public void Width_StaysAtTheVanillaChestWhenItDoesNotFollow(int boat, int vanilla, bool follow, int expected)
    {
        Assert.That(ChestSize.Width(boat, vanilla, follow), Is.EqualTo(expected));
    }

    [TestCase(10, 2, true, 10)]
    [TestCase(10, 2, false, 2)] // Karve
    [TestCase(10, 3, false, 3)] // Longship
    [TestCase(10, 4, false, 4)] // Ashlands longship
    public void Height_FollowsOnlyWhenAsked(int boat, int vanilla, bool follow, int expected)
    {
        Assert.That(ChestSize.Height(boat, vanilla, follow), Is.EqualTo(expected));
    }
}
