// ChestKeyTests.cs - unit tests of the stool chest identity rules (decision D-006).

using BoatStoolChests.Features.StoolChests.Domain;

namespace BoatStoolChests.Tests.Unit;

[TestFixture]
public class ChestKeyTests
{
    private const string Id = "0123456789abcdef0123456789abcdef";

    [Test]
    public void NewBoatId_IsValidAndUnique()
    {
        string first = ChestKey.NewBoatId();
        Assert.That(ChestKey.IsValidBoatId(first), Is.True);
        Assert.That(ChestKey.NewBoatId(), Is.Not.EqualTo(first));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("0123")]
    [TestCase("0123456789ABCDEF0123456789ABCDEF")]
    [TestCase("0123456789abcdef0123456789abcdeg")]
    public void IsValidBoatId_RejectsBadIds(string id)
    {
        Assert.That(ChestKey.IsValidBoatId(id), Is.False);
    }

    [Test]
    public void FormatAndTryParse_RoundTrip()
    {
        string key = ChestKey.Format(Id, 16);
        Assert.That(key, Is.EqualTo(Id + "#16"));
        Assert.That(ChestKey.TryParse(key, out string boat, out int stool), Is.True);
        Assert.That(boat, Is.EqualTo(Id));
        Assert.That(stool, Is.EqualTo(16));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("#3")]
    [TestCase("0123456789abcdef0123456789abcdef")]
    [TestCase("0123456789abcdef0123456789abcdef#")]
    [TestCase("0123456789abcdef0123456789abcdef#-1")]
    [TestCase("0123456789abcdef0123456789abcdef#x")]
    [TestCase("short#3")]
    public void TryParse_RejectsBadKeys(string key)
    {
        Assert.That(ChestKey.TryParse(key, out string boat, out int stool), Is.False);
        Assert.That(boat, Is.Null);
        Assert.That(stool, Is.EqualTo(-1));
    }

    [Test]
    public void StableIndexes_FollowHierarchyOrderNotInputOrder()
    {
        int[][] paths = new[] { new[] { 2, 0 }, new[] { 0, 5 }, new[] { 0, 1, 7 }, new[] { 0, 1 } };
        Assert.That(ChestKey.StableIndexes(paths), Is.EqualTo(new[] { 3, 2, 1, 0 }));
    }
}
