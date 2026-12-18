// DepositOrdersTests.cs - unit tests of the Deposit Order drop-down values.

using BoatStoolChests.Core;

namespace BoatStoolChests.Tests.Unit;

[TestFixture]
public class DepositOrdersTests
{
    [TestCase("From Top", "FromTop")]
    [TestCase("From Bottom", "FromBottom")]
    [TestCase("Game", "Game")]
    [TestCase("FromTop", "Game")]
    [TestCase("", "Game")]
    [TestCase(null, "Game")]
    public void Parse_NamesTheOrder_UnknownIsTheGameChoice(string name, string expected)
    {
        Assert.That(DepositOrders.Parse(name).ToString(), Is.EqualTo(expected));
    }

    [Test]
    public void Names_ListEveryOrderOnce()
    {
        Assert.That(DepositOrders.Names, Is.EqualTo(new[] { "From Top", "From Bottom", "Game" }));
    }
}
