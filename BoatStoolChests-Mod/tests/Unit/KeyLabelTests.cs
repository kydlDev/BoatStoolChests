// KeyLabelTests.cs - unit tests of how the stool chest key is written in the hover text.

using BoatStoolChests.Features.StoolChests.Domain;

namespace BoatStoolChests.Tests.Unit;

[TestFixture]
public class KeyLabelTests
{
    [TestCase("LeftShift", "Shift+E")]
    [TestCase("RightShift", "Shift+E")]
    [TestCase("LeftControl", "Ctrl+E")]
    [TestCase("RightAlt", "Alt+E")]
    [TestCase("LeftArrow", "LeftArrow+E")]
    public void Of_NamesTheHeldKeyFirst(string held, string expected)
    {
        Assert.That(KeyLabel.Of("E", new[] { held }), Is.EqualTo(expected));
    }

    [Test]
    public void Of_AKeyAloneAndSeveralHeldKeys()
    {
        Assert.That(KeyLabel.Of("G", new string[0]), Is.EqualTo("G"));
        Assert.That(KeyLabel.Of("RightArrow", new string[0]), Is.EqualTo("RightArrow"));
        Assert.That(KeyLabel.Of("E", new[] { "LeftControl", "LeftShift" }), Is.EqualTo("Ctrl+Shift+E"));
    }

    [Test]
    public void Of_NoKeyHasNoLabel()
    {
        Assert.That(KeyLabel.Of("None", new string[0]), Is.EqualTo(string.Empty));
    }
}
