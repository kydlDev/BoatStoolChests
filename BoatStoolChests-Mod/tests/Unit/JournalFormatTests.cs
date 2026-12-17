// JournalFormatTests.cs - unit tests of the chest journal text format (decision D-009).

using System;
using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;

namespace BoatStoolChests.Tests.Unit;

[TestFixture]
public class JournalFormatTests
{
    private const string Boat = "0123456789abcdef0123456789abcdef";

    private static JournalChest Chest(string key, int w, int h, params byte[] data)
    {
        JournalItem[] cells = new[]
            { new JournalItem(7, 3, "Wood", 20, 1, 0), new JournalItem(0, 0, "Stone", 5, 1, 2) };
        return new JournalChest(key, w, h, data, cells);
    }

    [Test]
    public void SerializeThenParse_KeepsEveryChestItsSizeItsDataAndItsCells()
    {
        JournalChest[] chests = new[] { Chest(Boat + "#0", 8, 4, 1, 2, 3), Chest(Boat + "#12", 5, 2, 9) };
        List<JournalChest> parsed = JournalFormat.Parse(JournalFormat.Serialize(chests), out int bad);
        Assert.That(bad, Is.EqualTo(0));
        Assert.That(parsed.Select(c => c.Key), Is.EqualTo(new[] { Boat + "#0", Boat + "#12" }));
        Assert.That(parsed[0].Width, Is.EqualTo(8));
        Assert.That(parsed[0].Height, Is.EqualTo(4));
        Assert.That(parsed[0].Items, Is.EqualTo(new byte[] { 1, 2, 3 }));
        Assert.That(parsed[0].Cells.Count, Is.EqualTo(2));
        Assert.That(parsed[0].Cells[0].X, Is.EqualTo(7));
        Assert.That(parsed[0].Cells[0].Prefab, Is.EqualTo("Wood"));
        Assert.That(parsed[0].Cells[1].Variant, Is.EqualTo(2));
    }

    [Test]
    public void Parse_SkipsABrokenChestLineAndItsItemsButKeepsTheOthers()
    {
        string good = JournalFormat.Serialize(new[] { Chest(Boat + "#1", 5, 2, 4) });
        string text = "chest,nonsense,5,2,,,,,,,AAAA\nitem,nonsense,,,0,0,Wood,1,1,0,\n" + good + "chest," + Boat +
                      "#2,5,2,,,,,,,%%%\n";
        List<JournalChest> parsed = JournalFormat.Parse(text, out int bad);
        Assert.That(bad, Is.EqualTo(2));
        Assert.That(parsed.Select(c => c.Key), Is.EqualTo(new[] { Boat + "#1" }));
        Assert.That(parsed[0].Cells.Count, Is.EqualTo(2));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("# only a comment\n")]
    public void Parse_NothingInNothingOut(string text)
    {
        Assert.That(JournalFormat.Parse(text, out int bad), Is.Empty);
        Assert.That(bad, Is.EqualTo(0));
    }

    [Test]
    public void Parse_AcceptsWindowsLineEndings()
    {
        string text = JournalFormat.Serialize(new[] { Chest(Boat + "#3", 6, 3, 7) }).Replace("\n", "\r\n");
        List<JournalChest> parsed = JournalFormat.Parse(text, out int bad);
        Assert.That(bad, Is.EqualTo(0));
        Assert.That(parsed[0].Cells.Count, Is.EqualTo(2));
    }

    [Test]
    public void SerializeThenParse_KeepsTheWorldOfEveryChest()
    {
        var chest = new JournalChest(Boat + "#1", 5, 2, new byte[] { 4 },
            new[] { new JournalItem(0, 0, "Wood", 3, 1, 0) }, "8812345");
        List<JournalChest> parsed = JournalFormat.Parse(JournalFormat.Serialize(new[] { chest }), out int bad);
        Assert.That(bad, Is.EqualTo(0));
        Assert.That(parsed.Single().World, Is.EqualTo("8812345"));
        Assert.That(parsed.Single().Cells.Count, Is.EqualTo(1));
    }

    [Test]
    public void Parse_AJournalWithoutTheWorldColumnStillLoads()
    {
        string old = JournalFormat.Header.Replace(",world", string.Empty) + "\nchest," + Boat + "#1,5,2,,,,,,," +
                     Convert.ToBase64String(new byte[] { 4 }) + "\nitem," + Boat + "#1,,,0,0,Wood,3,1,0,\n";
        List<JournalChest> parsed = JournalFormat.Parse(old, out int bad);
        Assert.That(bad, Is.EqualTo(0));
        Assert.That(parsed.Single().World, Is.EqualTo(string.Empty));
        Assert.That(parsed.Single().Cells.Count, Is.EqualTo(1));
    }
}
