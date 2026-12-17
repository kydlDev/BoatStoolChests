// SeatRulesTests.cs - unit tests of the seat rule's limits (D-022): reach, ties and the distance itself.

using BoatStoolChests.Features.StoolChests.Domain;

namespace BoatStoolChests.Tests.Unit;

[TestFixture]
public class SeatRulesTests
{
    private static readonly Point Origin = new(0f, 0f, 0f);
    private static readonly Point[] Nothing = new Point[0];

    [Test]
    public void Pick_ASeatExactlyAtTheLimitStillCounts()
    {
        var edge = new Point(SeatRules.MaxDistance, 0f, 0f);
        Assert.That(SeatRules.Pick(edge, new[] { Origin }, Nothing), Is.EqualTo(0));
        Assert.That(SeatRules.Pick(edge, Nothing, new[] { Origin }), Is.EqualTo(SeatRules.Mast));
    }

    [Test]
    public void Pick_JustPastTheLimitIsNoSeat()
    {
        var past = new Point(0.9f, 0f, 0f);
        Assert.That(SeatRules.Pick(past, new[] { Origin }, new[] { Origin }), Is.EqualTo(SeatRules.None));
    }

    [Test]
    public void Pick_OnATieTheLaterStoolAndThenTheMastWin()
    {
        Assert.That(SeatRules.Pick(Origin, new[] { Origin, Origin }, Nothing), Is.EqualTo(1));
        Assert.That(SeatRules.Pick(Origin, new[] { Origin }, new[] { Origin }), Is.EqualTo(SeatRules.Mast));
    }

    [Test]
    public void DistanceSquared_UsesTheDifferenceOnEveryAxis()
    {
        Assert.That(new Point(4f, 6f, 8f).DistanceSquared(new Point(1f, 2f, 3f)), Is.EqualTo(50f));
    }
}
