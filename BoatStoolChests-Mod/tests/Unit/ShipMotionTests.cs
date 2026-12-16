// ShipMotionTests.cs - unit tests of the stow / place rule of a ship's chests (decisions D-015, D-018).

using BoatStoolChests.Features.StoolChests.Domain;

namespace BoatStoolChests.Tests.Unit;

[TestFixture]
public class ShipMotionTests
{
    [Test]
    public void StillFor_GrowsWhileSlowAndRestartsWhenTheShipMoves()
    {
        Assert.That(ShipMotion.StillFor(0f, 0.1f, 1f), Is.EqualTo(1f));
        Assert.That(ShipMotion.StillFor(2f, 0.1f, 1f), Is.EqualTo(3f));
        Assert.That(ShipMotion.StillFor(2f, 0.15f, 1f), Is.EqualTo(0f)); // not below StillSpeed
        Assert.That(ShipMotion.StillFor(2f, 4f, 1f), Is.EqualTo(0f));
    }

    [TestCase(ChestState.Placed, 0.51f, ChestState.Stowed)]
    [TestCase(ChestState.Placed, 0.5f, ChestState.Placed)]
    [TestCase(ChestState.Placed, 0.3f, ChestState.Placed)] // drifting in waves: stays placed
    [TestCase(ChestState.Placed, 0f, ChestState.Placed)]
    public void Decide_PlacedChestsAreStowedOnlyWhenTheShipSails(ChestState now, float speed, ChestState expected)
    {
        Assert.That(ShipMotion.Decide(now, speed, 0f), Is.EqualTo(expected));
    }

    [TestCase(2.9f, ChestState.Stowed)]
    [TestCase(3f, ChestState.Placed)]
    [TestCase(10f, ChestState.Placed)]
    public void Decide_StowedChestsAreRePlacedAfterThreeStillSeconds(float stillFor, ChestState expected)
    {
        Assert.That(ShipMotion.Decide(ChestState.Stowed, 0f, stillFor), Is.EqualTo(expected));
    }

    [Test]
    public void Decide_ASailingShipNeverGetsItsChestsBack()
    {
        Assert.That(ShipMotion.Decide(ChestState.Stowed, 3f, 0f), Is.EqualTo(ChestState.Stowed));
    }
}
