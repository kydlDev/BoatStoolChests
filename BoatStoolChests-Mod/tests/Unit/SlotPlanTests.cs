// SlotPlanTests.cs - unit tests of the seat rule and of spreading stacks over the boat's chests (idea S1, D-022).

using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;

namespace BoatStoolChests.Tests.Unit;

[TestFixture]
public class SlotPlanTests
{
    private static readonly Point[] Stools =
        { new(0f, 0f, -2f), new(0.48f, -0.07f, 2.23f), new(-0.48f, -0.07f, 2.23f) };

    private static readonly Point[] Masts = { new(0f, 0.5f, 0f) };

    private static RepackItem Item(string prefab, int stack, int maxStack = 50)
    {
        return new RepackItem(prefab, stack, 1, 0, maxStack);
    }

    [Test]
    public void Seat_NearestStoolWithinReach()
    {
        Assert.That(SeatRules.Pick(new Point(0.5f, -0.07f, 2.2f), Stools, Masts), Is.EqualTo(1));
    }

    [Test]
    public void Seat_MastSeatIsRecognised()
    {
        Assert.That(SeatRules.Pick(new Point(0.1f, 0.5f, 0f), Stools, Masts), Is.EqualTo(SeatRules.Mast));
    }

    [Test]
    public void Seat_TooFarFromEverySeatIsNone()
    {
        Assert.That(SeatRules.Pick(new Point(3f, 0f, 0f), Stools, Masts), Is.EqualTo(SeatRules.None));
    }

    [Test]
    public void Distribute_FillsTheBoatChestFirstThenTheStoolsInOrder()
    {
        RepackItem[] items = { Item("Stone", 3), Item("Wood", 5), Item("Resin", 7), Item("Flint", 9), Item("Tin", 1) };
        List<SlotPlace> plan = SlotPlan.Distribute(items, new[] { new SlotSize(2, 2), new SlotSize(5, 2) });

        Assert.That(plan.Select(p => p.Slot), Is.EqualTo(new[] { 0, 0, 0, 0, 1 }));
        Assert.That(plan[4].Place.X, Is.EqualTo(0));
        Assert.That(plan[3].Place.Y, Is.EqualTo(1));
    }

    [Test]
    public void Distribute_MergesStacksAndKeepsEveryItem()
    {
        RepackItem[] items = { Item("Wood", 30), Item("Stone", 3), Item("Wood", 30) };
        List<SlotPlace> plan = SlotPlan.Distribute(items, new[] { new SlotSize(2, 2), new SlotSize(5, 2) });

        Assert.That(plan.Sum(p => p.Place.Stack), Is.EqualTo(63));
        Assert.That(plan.Count, Is.EqualTo(3));
    }

    [Test]
    public void Distribute_OverflowGoesIntoExtraRowsOfTheLastSlot()
    {
        RepackItem[] items = Enumerable.Range(0, 5).Select(i => Item("Sword", 1, 1)).ToArray();
        List<SlotPlace> plan = SlotPlan.Distribute(items, new[] { new SlotSize(2, 1) });

        Assert.That(plan.Count, Is.EqualTo(5));
        Assert.That(plan[4].Place.Y, Is.EqualTo(2));
    }

    [Test]
    public void Distribute_NoSlotsGivesNothing()
    {
        Assert.That(SlotPlan.Distribute(new[] { Item("Wood", 1) }, new SlotSize[0]), Is.Empty);
    }

    [Test]
    public void Choice_SeatedViewWins()
    {
        Assert.That(ViewChoice.Pick(2, 3, 1f), Is.EqualTo(2));
    }

    [Test]
    public void Choice_FreshRememberedSeatIsUsedWhenStanding()
    {
        Assert.That(ViewChoice.Pick(ViewChoice.NoView, 3, 30f), Is.EqualTo(3));
    }

    [Test]
    public void Choice_OldRememberedSeatFallsBackToTheBoatChest()
    {
        Assert.That(ViewChoice.Pick(ViewChoice.NoView, 3, 61f), Is.EqualTo(0));
    }

    [Test]
    public void Choice_NothingKnownIsTheBoatChest()
    {
        Assert.That(ViewChoice.Pick(ViewChoice.NoView, ViewChoice.NoView, 0f), Is.EqualTo(0));
    }
}
