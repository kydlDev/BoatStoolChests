// ChestRepackTests.cs - unit tests of the re-pack rule for closed chests (decision D-010).

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;

namespace BoatStoolChests.Tests.Unit;

[TestFixture]
public class ChestRepackTests
{
    [Test]
    public void StacksWithDifferentData_AreNotMerged()
    {
        RepackItem[] items = new[]
            { new RepackItem("Wood", 10, 1, 0, 50, "a"), new RepackItem("Wood", 5, 1, 0, 50, "b") };
        Assert.That(ChestRepack.Plan(items, 5, 2).Select(p => p.Stack), Is.EqualTo(new[] { 10, 5 }));
    }

    private static RepackItem Wood(int stack)
    {
        return new RepackItem("Wood", stack, 1, 0, 50);
    }

    [Test]
    public void Merge_PartialStacksOfTheSameItemFillUpAndTheRestMovesOn()
    {
        List<RepackPlace> plan = ChestRepack.Plan(new[] { Wood(20), Wood(30), Wood(40) }, 5, 2);

        Assert.That(plan.Select(p => p.Stack), Is.EqualTo(new[] { 50, 40 }));
    }

    [Test]
    public void Merge_NeverMergesDifferentItemsQualitiesOrVariants()
    {
        RepackItem[] items = new[]
        {
            new RepackItem("Wood", 10, 1, 0, 50), new RepackItem("Wood", 10, 2, 0, 50),
            new RepackItem("Wood", 10, 1, 1, 50), new RepackItem("Resin", 10, 1, 0, 50)
        };

        Assert.That(ChestRepack.Plan(items, 5, 2).Count, Is.EqualTo(4));
    }

    [Test]
    public void Merge_NeverMergesUnstackableItems()
    {
        RepackItem[] items = new[] { new RepackItem("Sword", 1, 1, 0, 1), new RepackItem("Sword", 1, 1, 0, 1) };

        Assert.That(ChestRepack.Plan(items, 5, 2).Select(p => p.Source), Is.EqualTo(new[] { 0, 1 }));
    }

    [Test]
    public void Fill_EmptyCellsCloseUpInReadingOrder()
    {
        List<RepackPlace> plan =
            ChestRepack.Plan(new[] { Wood(50), new RepackItem("Resin", 5, 1, 0, 50), Wood(50) }, 2, 2);

        Assert.That(plan.Select(p => (p.X, p.Y)), Is.EqualTo(new[] { (0, 0), (1, 0), (0, 1) }));
        Assert.That(plan.Select(p => p.Stack), Is.EqualTo(new[] { 50, 50, 5 }));
    }

    [Test]
    public void Totals_AreKeptPerItem()
    {
        var items = new List<RepackItem> { Wood(7), Wood(44), Wood(3), Wood(49) };

        Assert.That(ChestRepack.Plan(items, 8, 4).Sum(p => p.Stack), Is.EqualTo(103));
    }

    [Test]
    public void Empty_GivesNothing()
    {
        Assert.That(ChestRepack.Plan(new RepackItem[0], 5, 2), Is.Empty);
    }
}
