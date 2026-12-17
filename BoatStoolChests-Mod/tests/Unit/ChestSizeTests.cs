// ChestSizeTests.cs - unit tests of the stool chest size rule (decision D-016).

using BoatStoolChests.Features.StoolChests.Domain;

namespace BoatStoolChests.Tests.Unit;

[TestFixture]
public class ChestSizeTests
{
    [TestCase(-3, 5)]
    [TestCase(0, 5)]
    [TestCase(2, 5)] // Karve boat chest 2 wide: the minimum of 5
    [TestCase(5, 5)]
    [TestCase(6, 6)] // Longship
    [TestCase(8, 8)] // Ashlands longship
    [TestCase(9, 9)] // a mod made the boat chest wider: the stool chests follow
    [TestCase(40, 40)]
    public void Width_IsTheBoatChestWidthButAtLeastFive(int boat, int expected)
    {
        Assert.That(ChestSize.Width(boat), Is.EqualTo(expected));
    }

    [TestCase(-1, 2)]
    [TestCase(0, 2)]
    [TestCase(1, 2)]
    [TestCase(2, 2)] // Karve
    [TestCase(3, 3)] // Longship
    [TestCase(4, 4)] // Ashlands longship
    [TestCase(7, 7)]
    [TestCase(10, 10)] // a mod made the boat chest 8x10: the stool chests follow
    public void Height_IsTheBoatChestHeightButAtLeastTwo(int boat, int expected)
    {
        Assert.That(ChestSize.Height(boat), Is.EqualTo(expected));
    }
}
