// JournalRowTests.cs - unit tests of which journal rows are read and which are refused.

using System;
using System.Collections.Generic;
using System.Linq;
using BoatStoolChests.Features.StoolChests.Domain;

namespace BoatStoolChests.Tests.Unit;

[TestFixture]
public class JournalRowTests
{
    private const string Key = "0123456789abcdef0123456789abcdef#1";

    private static readonly string Data = Convert.ToBase64String(new byte[] { 4 });

    private static string Good => JournalFormat.Header + "\nchest," + Key + ",5,2,,,,,,," + Data + ",77\n";

    [TestCase("item," + Key + ",,,x,0,Wood,3,1,0,,77")]
    [TestCase("item," + Key + ",,,0,x,Wood,3,1,0,,77")]
    [TestCase("item," + Key + ",,,0,0,Wood,x,1,0,,77")]
    [TestCase("item," + Key + ",,,0,0,Wood,3,x,0,,77")]
    [TestCase("item," + Key + ",,,0,0,Wood,3,1,x,,77")]
    [TestCase("item," + Key + ",,,0,0,Wood,3,1,0,,77,extra")]
    [TestCase("item," + Key + ",,,0,0")]
    [TestCase("item")]
    [TestCase("item,another#1,,,0,0,Wood,3,1,0,,77")]
    [TestCase("note," + Key + ",,,0,0,Wood,3,1,0,,77")]
    public void Parse_AnUnreadableOrForeignRowAddsNoCell(string row)
    {
        List<JournalChest> chests = JournalFormat.Parse(Good + row + "\n", out int bad);
        Assert.That(bad, Is.EqualTo(0));
        Assert.That(chests.Single().Cells, Is.Empty);
    }

    [TestCase("0", "2")]
    [TestCase("5", "0")]
    [TestCase("x", "2")]
    [TestCase("5", "x")]
    public void Parse_AChestWithoutASizeIsRefused(string width, string height)
    {
        string text = "chest," + Key + "," + width + "," + height + ",,,,,,," + Data + ",77\n";
        Assert.That(JournalFormat.Parse(text, out int bad), Is.Empty);
        Assert.That(bad, Is.EqualTo(1));
    }

    [TestCase("chest," + Key + ",5,2")]
    [TestCase("chest," + Key + ",5,2,,,,,,,BA==,77,extra")]
    public void Parse_AChestRowWithTheWrongNumberOfColumnsIsRefused(string row)
    {
        Assert.That(JournalFormat.Parse(row + "\n", out int bad), Is.Empty);
        Assert.That(bad, Is.EqualTo(1));
    }

    [Test]
    public void Parse_WindowsLineEndingsDoNotStickToTheWorld()
    {
        List<JournalChest> chests = JournalFormat.Parse(Good.Replace("\n", "\r\n"), out _);
        Assert.That(chests.Single().World, Is.EqualTo("77"));
    }

    [Test]
    public void Serialize_StartsWithTheColumnNames()
    {
        Assert.That(JournalFormat.Serialize(new JournalChest[0]), Is.EqualTo(JournalFormat.Header + "\n"));
    }

    [Test]
    public void AChestWithoutAWorldHasAnEmptyOne()
    {
        var chest = new JournalChest(Key, 5, 2, new byte[0], new JournalItem[0], null);
        Assert.That(chest.World, Is.EqualTo(string.Empty));
    }
}
