// OverviewLayoutTests.cs - unit tests of the mast overview's block layout (D-027 stage C).

using BoatStoolChests.Features.StoolChests.Domain;

namespace BoatStoolChests.Tests.Unit;

[TestFixture]
public class OverviewLayoutTests
{
    [Test]
    public void Layout_ChestsFollowEachOtherWithoutGap()
    {
        var layout = new OverviewLayout(new[] { 3, 2, 2 }, 8);
        Assert.That(layout.Offset(0), Is.EqualTo(0));
        Assert.That(layout.Offset(1), Is.EqualTo(3));
        Assert.That(layout.Offset(2), Is.EqualTo(5));
        Assert.That(layout.TotalRows, Is.EqualTo(7));
        Assert.That(layout.Count, Is.EqualTo(3));
        Assert.That(layout.Width, Is.EqualTo(8));
    }

    [Test]
    public void Locate_FindsTheChestAndItsLocalRow()
    {
        var layout = new OverviewLayout(new[] { 3, 2, 2 }, 8);
        Assert.That(layout.Locate(0, out int local), Is.EqualTo(0));
        Assert.That(local, Is.EqualTo(0));
        Assert.That(layout.Locate(4, out local), Is.EqualTo(1));
        Assert.That(local, Is.EqualTo(1));
        Assert.That(layout.Locate(6, out local), Is.EqualTo(2));
        Assert.That(local, Is.EqualTo(1));
        Assert.That(layout.Locate(7, out _), Is.EqualTo(-1));
        Assert.That(layout.Locate(-1, out _), Is.EqualTo(-1));
    }

    [Test]
    public void Layout_AChestHasAtLeastOneRowAndAtLeastOneColumn()
    {
        var layout = new OverviewLayout(new[] { 0 }, 0);
        Assert.That(layout.Rows(0), Is.EqualTo(1));
        Assert.That(layout.Width, Is.EqualTo(1));
    }

    [Test]
    public void Outgrown_OnlyWhenTheChestNeedsMoreRowsThanTheWindowHasForIt()
    {
        var layout = new OverviewLayout(new[] { 2, 2 }, 5);
        Assert.That(layout.Outgrown(0, 2), Is.False);
        Assert.That(layout.Outgrown(0, 3), Is.True);
        Assert.That(layout.Outgrown(1, 1), Is.False);
    }

    [Test]
    public void WidthOf_TheWidestChestDecides()
    {
        Assert.That(OverviewLayout.WidthOf(new[] { 5, 8, 5 }), Is.EqualTo(8));
        Assert.That(OverviewLayout.WidthOf(new int[0]), Is.EqualTo(1));
    }
}
